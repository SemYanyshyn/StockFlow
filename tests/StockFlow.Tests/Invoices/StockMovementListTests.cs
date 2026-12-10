using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Warehouses;
using StockFlow.Domain;
using StockFlow.UI.ViewModels;
using Xunit;

namespace StockFlow.Tests.Invoices;

public sealed class StockMovementListTests
{
    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Employee)]
    public async Task BothRolesCanLoadAndViewReadOnlyDetails(UserRole role)
    {
        var f = new Fixture(role); var vm = f.ViewModel();
        await vm.LoadAsync();
        var row = Assert.Single(vm.Movements);
        Assert.Equal("5 кг", row.QuantityText);
        await vm.ViewCommand.ExecuteAsync(row);
        Assert.Equal("Примітка", vm.Details!.Data.Note);
        Assert.Equal("Постачальник", vm.Details.Data.SupplierName);
        Assert.False(vm.IsListOpen);
        vm.BackCommand.Execute(null);
        Assert.True(vm.IsListOpen);
        Assert.Equal(role == UserRole.Employee, vm.IsEmployee);
        Assert.Equal(role == UserRole.Employee, vm.CanCreateMovement);
    }

    [Fact]
    public void StockFlowResolvesInvoiceServicesWithoutOpeningDatabase()
    {
        var services = new ServiceCollection().AddStockFlow(new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["ConnectionStrings:StockFlow"] = "Host=127.0.0.1;Port=1;Database=test;Username=test" }).Build());
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        Assert.NotNull(provider.GetRequiredService<StockMovementQueryService>());
        Assert.IsType<StockMovementEditorService>(provider.GetRequiredService<IStockMovementEditorService>());
        Assert.IsType<StockRepository>(provider.GetService<IStockRepository>());
    }

    [Fact]
    public async Task AdminCannotOpenEditorEvenWhenCommandIsInvokedDirectly()
    {
        var f = new Fixture(UserRole.Admin);
        var vm = f.ViewModel();
        Assert.False(vm.CreateCommand.CanExecute(null));
        await vm.CreateCommand.ExecuteAsync(null);
        Assert.Null(vm.Editor);
        Assert.Equal(0, f.EditorLoads);
    }

    [Fact]
    public async Task ServiceRefusalKeepsFormOpenAndDoesNotRefreshList()
    {
        var f = new Fixture { SaveResult = StockMovementRegistrationResult.Failure("Недостатньо товару на складі") };
        var vm = f.ViewModel();
        await vm.CreateCommand.ExecuteAsync(null);
        var editor = Assert.IsType<StockMovementEditorViewModel>(vm.Editor);
        Fill(editor);
        editor.SelectedSupplier = editor.Suppliers[0];
        editor.SelectedType = editor.Types[1];
        Assert.Null(editor.SelectedSupplier);
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Equal("Недостатньо товару на складі", editor.ErrorMessage);
        Assert.Same(editor, vm.Editor);
        Assert.Null(f.Submitted!.SupplierId);
        Assert.Equal(0, f.ReadCount);
    }

    [Fact]
    public async Task SuccessfulSaveClosesFormAndReloadsWithCurrentFilters()
    {
        var f = new Fixture();
        var vm = f.ViewModel();
        vm.FilterType = MovementType.Receipt;
        await vm.PendingApply;
        var beforeSave = f.ReadCount;
        await vm.CreateCommand.ExecuteAsync(null);
        var editor = Assert.IsType<StockMovementEditorViewModel>(vm.Editor);
        Fill(editor);
        editor.SelectedSupplier = editor.Suppliers[0];
        editor.Note = "  прийнято  ";
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Null(vm.Editor);
        Assert.True(vm.IsListOpen);
        Assert.Equal(MovementType.Receipt, f.LastFilter!.Type);
        Assert.Equal("прийнято", f.Submitted!.Note);
        Assert.Equal(editor.Number, f.Submitted.Number);
        Assert.Equal(beforeSave + 1, f.ReadCount);
    }

    [Fact]
    public async Task FilterChangedWhileEditorOpensIsNotLostOnCancel()
    {
        using var gate = new ManualResetEventSlim(false);
        var f = new Fixture { EditorGate = gate };
        var vm = f.ViewModel();
        await vm.LoadAsync();
        var open = vm.CreateCommand.ExecuteAsync(null);
        vm.FilterType = MovementType.WriteOff;
        gate.Set();
        await open.WaitAsync(TimeSpan.FromSeconds(5));
        var editor = Assert.IsType<StockMovementEditorViewModel>(vm.Editor);
        editor.CancelCommand.Execute(null);
        Assert.True(vm.IsListOpen);
        Assert.Equal(2, f.ReadCount);
        Assert.Equal(MovementType.WriteOff, f.LastFilter!.Type);
    }

    private static void Fill(StockMovementEditorViewModel editor)
    {
        editor.SelectedProduct = editor.Products[0];
        editor.SelectedWarehouse = editor.Warehouses[0];
        editor.QuantityText = "5";
    }

    [Fact]
    public async Task DatabaseFailureOpeningFormShowsErrorKeepsFilterAndCanRetry()
    {
        var f = new Fixture { EditorLoadError = new IOException("private database detail") };
        var vm = f.ViewModel();
        vm.FilterType = MovementType.Receipt;
        await vm.PendingApply;

        await vm.CreateCommand.ExecuteAsync(null);

        Assert.Null(vm.Editor);
        Assert.True(vm.IsListOpen);
        Assert.Equal(MovementType.Receipt, vm.FilterType);
        Assert.Contains("Не вдалося відкрити форму", vm.ListError);
        Assert.False(vm.IsBusy);
        AssertSafeError(Assert.Single(f.Logger.Entries), "відкриття форми");

        f.EditorLoadError = null;
        await vm.CreateCommand.ExecuteAsync(null);
        Assert.NotNull(vm.Editor);
    }

    [Fact]
    public async Task DatabaseFailureSavingKeepsFormAndEnteredValuesAndCanRetry()
    {
        var f = new Fixture { SaveError = new IOException("private database detail") };
        var vm = f.ViewModel();
        await vm.CreateCommand.ExecuteAsync(null);
        var editor = Assert.IsType<StockMovementEditorViewModel>(vm.Editor);
        Fill(editor);
        editor.SelectedSupplier = editor.Suppliers[0];
        editor.Note = "Залишити введений текст";
        editor.Date = new DateTime(2026, 11, 18);

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Same(editor, vm.Editor);
        Assert.Equal("5", editor.QuantityText);
        Assert.Equal("Залишити введений текст", editor.Note);
        Assert.Equal(new DateTime(2026, 11, 18), editor.Date);
        Assert.Same(editor.Suppliers[0], editor.SelectedSupplier);
        Assert.Contains("Не вдалося зберегти", editor.ErrorMessage);
        Assert.False(editor.IsSaving);
        AssertSafeError(Assert.Single(f.EditorLogger.Entries), "збереження форми");
        Assert.Empty(f.Logger.Entries);

        f.SaveError = null;
        await editor.SaveCommand.ExecuteAsync(null);
        Assert.Null(vm.Editor);
    }

    [Fact]
    public async Task DatabaseFailureFilteringPreservesLastRowsAndCurrentFilter()
    {
        var f = new Fixture();
        var vm = f.ViewModel();
        await vm.LoadAsync();
        var rows = vm.Movements;
        f.ReadError = new IOException("private database detail");

        vm.FilterType = MovementType.Receipt;
        await vm.PendingApply;

        Assert.Same(rows, vm.Movements);
        Assert.Equal(MovementType.Receipt, vm.FilterType);
        Assert.Contains("Не вдалося завантажити", vm.ListError);
        Assert.False(vm.IsBusy);
        AssertSafeError(Assert.Single(f.Logger.Entries), "завантаження списку");

        f.ReadError = null;
        await vm.LoadAsync();
        Assert.Null(vm.ListError);
        Assert.Equal(MovementType.Receipt, f.LastFilter!.Type);
    }

    [Fact]
    public async Task PreviouslyLoggedConnectionFailureIsShownButNotLoggedAgain()
    {
        var f = new Fixture { ReadError = new DatabaseOpenException() };
        var vm = f.ViewModel();
        await vm.LoadAsync();
        Assert.Contains("Не вдалося завантажити", vm.ListError);
        Assert.Empty(f.Logger.Entries);
    }

    private static void AssertSafeError(LogEntry entry, string operation)
    {
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains(operation, entry.Message);
        Assert.Contains(nameof(IOException), entry.Message);
        Assert.DoesNotContain("private database detail", entry.Message);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public async Task EmptyDatabaseNoMatchAndFailureAreDifferentStatesAndCanRetry()
    {
        var f = new Fixture { List = new(Array.Empty<StockMovementDetails>(), false) }; var vm = f.ViewModel();
        await vm.LoadAsync();
        Assert.Equal("Накладних ще немає.", vm.EmptyMessage);
        f.List = f.List with { HasAny = true };
        await vm.LoadAsync();
        Assert.Equal("За обраними фільтрами накладних не знайдено.", vm.EmptyMessage);
        f.ReadError = new IOException("private SQL password");
        await vm.LoadAsync();
        Assert.Null(vm.EmptyMessage);
        Assert.Empty(vm.Movements);
        Assert.Contains("Не вдалося завантажити", vm.ListError);
        Assert.DoesNotContain("password", vm.ListError);
        f.ReadError = null;
        await vm.LoadAsync();
        Assert.Null(vm.ListError);
        Assert.NotNull(vm.EmptyMessage);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task FiltersApplyAutomaticallyAndClearReloadsOnce()
    {
        var f = new Fixture(); var vm = f.ViewModel(); vm.SearchDelay = TimeSpan.Zero;
        vm.SearchNumber = "  нк-01 "; await vm.PendingApply;
        vm.FilterType = MovementType.WriteOff; await vm.PendingApply;
        vm.FilterWarehouseId = 2; await vm.PendingApply;
        vm.DateFrom = new(2026, 11, 1, 12, 0, 0); await vm.PendingApply;
        vm.DateTo = new(2026, 11, 13, 12, 0, 0); await vm.PendingApply;
        Assert.Equal(5, f.ReadCount);
        Assert.Equal(new StockMovementFilter("нк-01", MovementType.WriteOff, 2, new(2026, 11, 1), new(2026, 11, 13)), f.LastFilter);
        await vm.ClearFiltersCommand.ExecuteAsync(null);
        Assert.Equal(6, f.ReadCount);
        Assert.Equal(new StockMovementFilter(""), f.LastFilter);
        Assert.Equal("Усі типи", vm.SelectedFilterType.Name);
        Assert.Equal("Усі склади", vm.SelectedFilterWarehouse.Name);
    }

    [Fact]
    public async Task NumberSearchWaitsForTypingToStop()
    {
        var f = new Fixture(); var vm = f.ViewModel(); vm.SearchDelay = TimeSpan.FromMilliseconds(50);
        vm.SearchNumber = "н"; vm.SearchNumber = "нк"; vm.SearchNumber = "нк-01";
        Assert.Equal(0, f.ReadCount);
        await vm.PendingApply;
        Assert.Equal(1, f.ReadCount);
        Assert.Equal("нк-01", f.LastFilter!.Number);
    }

    [Fact]
    public async Task FilterChangedDuringLoadReloadsWithLatestFilter()
    {
        var f = new Fixture { Gate = new ManualResetEventSlim(false) }; var vm = f.ViewModel();
        var first = vm.LoadAsync();
        Assert.True(vm.IsBusy);
        vm.FilterType = MovementType.Receipt;
        f.Gate.Set();
        await first;
        await vm.PendingApply;
        Assert.Equal(2, f.ReadCount);
        Assert.Equal(MovementType.Receipt, f.LastFilter!.Type);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task FilterChangedWhileDetailsLoadReloadsListWithLatestFilter()
    {
        var f = new Fixture { DetailGate = new ManualResetEventSlim(false) }; var vm = f.ViewModel();
        await vm.LoadAsync();
        var view = vm.ViewCommand.ExecuteAsync(vm.Movements[0]);
        Assert.True(vm.IsBusy);
        vm.FilterType = MovementType.Receipt;
        f.DetailGate.Set();
        await view;
        Assert.Equal(2, f.ReadCount);
        Assert.Equal(MovementType.Receipt, f.LastFilter!.Type);
        Assert.False(vm.IsListOpen);
        vm.BackCommand.Execute(null);
        Assert.True(vm.IsListOpen);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task SearchTypedWhileDetailsFailReloadsListAndKeepsDetailError()
    {
        var f = new Fixture { DetailGate = new ManualResetEventSlim(false), DetailError = new IOException("private query") };
        var vm = f.ViewModel(); vm.SearchDelay = TimeSpan.Zero;
        await vm.LoadAsync();
        var view = vm.ViewCommand.ExecuteAsync(vm.Movements[0]);
        vm.SearchNumber = "нк-01";
        f.DetailGate.Set();
        await view;
        Assert.Equal(2, f.ReadCount);
        Assert.Equal("нк-01", f.LastFilter!.Number);
        Assert.True(vm.IsListOpen);
        Assert.Contains("Не вдалося завантажити деталі", vm.ListError);
        Assert.False(vm.IsBusy);
    }

    [Fact]
    public async Task InvalidDateRangeShowsErrorWithoutQuery()
    {
        var f = new Fixture(); var vm = f.ViewModel();
        vm.DateFrom = new(2026, 11, 14); await vm.PendingApply;
        var reads = f.ReadCount;
        vm.DateTo = new(2026, 11, 13); await vm.PendingApply;
        Assert.Equal(reads, f.ReadCount);
        Assert.NotNull(vm.ListError);
        Assert.Empty(f.Logger.Entries);
    }

    [Fact]
    public void InvalidRangeRejectedBeforeRepositoryAndSameDayTimesNormalize()
    {
        var f = new Fixture(); var query = new StockMovementQueryService(f);
        Assert.Throws<ValidationException>(() => query.Search(new(DateFrom: new(2026, 11, 14), DateTo: new(2026, 11, 13))));
        Assert.Equal(0, f.ReadCount);
        query.Search(new(DateFrom: new(2026, 11, 13, 23, 0, 0), DateTo: new(2026, 11, 13)));
        Assert.Equal(new StockMovementFilter(DateFrom: new(2026, 11, 13), DateTo: new(2026, 11, 13)), f.LastFilter);
    }

    [Fact]
    public void InvalidTypeOrWarehouseIsRejectedBeforeQuery()
    {
        var f = new Fixture(); var query = new StockMovementQueryService(f);
        Assert.Throws<ValidationException>(() => query.Search(new(Type: (MovementType)99)));
        Assert.Throws<ValidationException>(() => query.Search(new(WarehouseId: 0)));
        Assert.Equal(0, f.ReadCount);
    }

    [Fact]
    public async Task MissingDetailsAndDetailFailureKeepListAndShowSafeError()
    {
        var f = new Fixture { MissingDetails = true }; var vm = f.ViewModel();
        await vm.LoadAsync();
        await vm.ViewCommand.ExecuteAsync(vm.Movements[0]);
        Assert.True(vm.IsListOpen);
        Assert.Contains("не знайдено", vm.ListError);
        f.DetailError = new IOException("private query");
        await vm.ViewCommand.ExecuteAsync(vm.Movements[0]);
        Assert.True(vm.IsListOpen);
        Assert.Contains("Не вдалося завантажити деталі", vm.ListError);
        Assert.DoesNotContain("private", vm.ListError);
    }

    [Fact]
    public async Task WarehouseFailureDoesNotHideRowsAndCanRetry()
    {
        var f = new Fixture { WarehouseError = true }; var vm = f.ViewModel();
        await vm.LoadAsync();
        Assert.Single(vm.Movements);
        Assert.NotNull(vm.FilterError);
        f.WarehouseError = false;
        await vm.LoadAsync();
        Assert.Null(vm.FilterError);
        Assert.Equal(2, vm.WarehouseOptions.Count);
    }

    [Theory]
    [InlineData(UnitOfMeasure.Piece, "2 шт.")]
    [InlineData(UnitOfMeasure.Kilogram, "2 кг")]
    [InlineData(UnitOfMeasure.Liter, "2 л")]
    public void DisplaySupportsAllUnitsAndOptionalDetails(UnitOfMeasure unit, string text)
    {
        var row = new StockMovementRow(Fixture.Row() with { Type = MovementType.WriteOff, Quantity = 2, Unit = unit, Note = null, SupplierName = null });
        Assert.Equal(text, row.QuantityText);
        Assert.Equal("Списання", row.TypeText);
        Assert.False(row.HasSupplier);
        Assert.Equal("Примітки немає", row.NoteText);
    }

    private sealed class Fixture(UserRole role = UserRole.Employee)
        : ICurrentUserContext, IStockMovementReadRepository, IWarehouseRepository, IStockMovementEditorService
    {
        public User CurrentUser { get; } = new() { Id = 7, FullName = "Працівник", Role = role };
        public static StockMovementDetails Row(int id = 1) => new(id, "НК-001", new(2026, 11, 13),
            MovementType.Receipt, "Товар", 5, UnitOfMeasure.Kilogram, "Склад", "Працівник", "Постачальник", "Примітка");
        public StockMovementList List { get; set; } = new(new[] { Row() }, true);
        public StockMovementFilter? LastFilter { get; private set; }
        public Exception? ReadError { get; set; }
        public Exception? DetailError { get; set; }
        public Exception? EditorLoadError { get; set; }
        public Exception? SaveError { get; set; }
        public bool WarehouseError { get; set; }
        public int ReadCount { get; private set; }
        public bool MissingDetails { get; set; }
        public ManualResetEventSlim? Gate { get; set; }
        public ManualResetEventSlim? DetailGate { get; set; }
        public ManualResetEventSlim? EditorGate { get; init; }
        public int EditorLoads { get; private set; }
        public StockMovement? Submitted { get; private set; }
        public StockMovementRegistrationResult SaveResult { get; init; } = StockMovementRegistrationResult.Success(1);
        public FakeLogger<StockMovementsViewModel> Logger { get; } = new();
        public FakeLogger<StockMovementEditorViewModel> EditorLogger { get; } = new();
        public StockMovementsViewModel ViewModel() =>
            new(new(this), new(this, this, NullLogger<WarehouseService>.Instance), this, this, Logger, EditorLogger);
        public StockMovementEditorData Load()
        {
            if (EditorGate is not null && !EditorGate.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("The editor test did not release its gate.");
            EditorLoads++;
            if (EditorLoadError is not null) throw EditorLoadError;
            return new("НК-777", CurrentUser.FullName, new[] { new Product { Id = 1, Name = "Товар" } },
                GetAll(), new[] { new Supplier { Id = 1, Name = "Постачальник" } });
        }
        public StockMovementRegistrationResult Save(StockMovement request)
        {
            Submitted = request;
            if (SaveError is not null) throw SaveError;
            return SaveResult;
        }
        public StockMovementList Search(StockMovementFilter filter)
        {
            Gate?.Wait();
            ReadCount++; LastFilter = filter;
            if (ReadError is not null) throw ReadError;
            return List;
        }
        public StockMovementDetails? GetById(int id)
        {
            DetailGate?.Wait();
            if (DetailError is not null) throw DetailError;
            return MissingDetails ? null : Row(id);
        }
        public IReadOnlyList<Warehouse> GetAll() => WarehouseError ? throw new IOException() : new[] { new Warehouse { Id = 1, Name = "Склад" } };
        public int Add(Warehouse warehouse) => throw new NotSupportedException();
        public bool Update(Warehouse warehouse) => throw new NotSupportedException();
        public bool Delete(int id) => throw new NotSupportedException();
    }
}

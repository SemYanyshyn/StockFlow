using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.Domain;

namespace StockFlow.UI.ViewModels;

public class StockBalancesViewModel : ViewModelBase
{
    private readonly StockService _stockService;
    private readonly WarehouseService _warehouseService;
    private readonly List<StockBalanceRowItem> _allRows = new();
    private Task? _loadTask;

    public ObservableCollection<StockBalanceRowItem> FilteredRows { get; } = new();
    public ObservableCollection<Warehouse> Warehouses { get; } = new();
    public bool IsEmpty => !IsBusy && FilteredRows.Count == 0;
    public bool CanManageMinThreshold { get; }
    public IAsyncRelayCommand SaveMinThresholdCommand { get; }

    public const string InvalidMinThresholdInputMessage =
        "Введіть ціле невід'ємне значення мінімальної норми.";

    private string _searchText = string.Empty;
    public string SearchText
    {
        get => _searchText;
        set
        {
            var normalized = value ?? string.Empty;
            if (_searchText != normalized)
            {
                _searchText = normalized;
                OnPropertyChanged(nameof(SearchText));
                ApplyFilter();
            }
        }
    }

    private Warehouse? _selectedWarehouse;
    public Warehouse? SelectedWarehouse
    {
        get => _selectedWarehouse;
        set
        {
            if (_selectedWarehouse != value)
            {
                _selectedWarehouse = value;
                OnPropertyChanged(nameof(SelectedWarehouse));
                ApplyFilter();
            }
        }
    }

    private StockBalanceRowItem? _selectedRow;
    public StockBalanceRowItem? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (_selectedRow != value)
            {
                _selectedRow = value;
                MinThresholdInput = value?.MinThreshold.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
                OnPropertyChanged(nameof(SelectedRow));
                SaveMinThresholdCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private string _minThresholdInput = string.Empty;
    public string MinThresholdInput
    {
        get => _minThresholdInput;
        set
        {
            var normalized = value ?? string.Empty;
            if (_minThresholdInput != normalized)
            {
                _minThresholdInput = normalized;
                OnPropertyChanged(nameof(MinThresholdInput));
            }
        }
    }

    private bool _onlyCritical;
    public bool OnlyCritical
    {
        get => _onlyCritical;
        set
        {
            if (_onlyCritical != value)
            {
                _onlyCritical = value;
                OnPropertyChanged(nameof(OnlyCritical));
                ApplyFilter();
            }
        }
    }

    public StockBalancesViewModel(
        StockService stockService,
        WarehouseService warehouseService,
        ICurrentUserContext currentUser,
        ILogger<StockBalancesViewModel> logger) : base(logger)
    {
        _stockService = stockService;
        _warehouseService = warehouseService;
        CanManageMinThreshold = currentUser.IsAuthenticated && currentUser.IsAdmin;
        SaveMinThresholdCommand = new AsyncRelayCommand(
            SaveMinThresholdAsync,
            () => CanManageMinThreshold && SelectedRow is not null && !IsBusy);

        _ = LoadAsync();
    }

    public Task LoadAsync()
    {
        if (_loadTask is { IsCompleted: false })
            return _loadTask;

        _loadTask = LoadDataAsync();
        return _loadTask;
    }

    protected override void OnIsBusyChanged(bool isBusy)
    {
        OnPropertyChanged(nameof(IsEmpty));
        SaveMinThresholdCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadDataAsync()
    {
        try
        {
            await RunSafeAsync(async () =>
            {
                ErrorMessage = string.Empty;
                var data = await Task.Run(() => (_warehouseService.GetAll(), _stockService.GetRows()));
                Warehouses.Clear();
                var allOption = new Warehouse { Id = 0, Name = "Усі склади" };
                Warehouses.Add(allOption);
                foreach (var warehouse in data.Item1)
                    Warehouses.Add(warehouse);

                _selectedWarehouse = allOption;
                OnPropertyChanged(nameof(SelectedWarehouse));
                SetRows(data.Item2);
            }, "Не вдалося завантажити залишки. Перевірте з'єднання і спробуйте ще раз.");

            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                _allRows.Clear();
                FilteredRows.Clear();
                OnPropertyChanged(nameof(IsEmpty));
            }
        }
        finally
        {
            _loadTask = null;
        }
    }

    private async Task SaveMinThresholdAsync()
    {
        if (IsBusy)
            return;

        ErrorMessage = string.Empty;
        if (SelectedRow is not { } selectedRow)
        {
            ErrorMessage = "Оберіть рядок залишку для зміни мінімальної норми.";
            return;
        }

        if (!int.TryParse(MinThresholdInput, NumberStyles.Integer, CultureInfo.InvariantCulture, out var minThreshold) ||
            minThreshold < 0)
        {
            ErrorMessage = InvalidMinThresholdInputMessage;
            return;
        }

        await RunSafeAsync(async () =>
        {
            await Task.Run(() =>
                _stockService.UpdateMinThreshold(selectedRow.ProductId, selectedRow.WarehouseId, minThreshold));
            var rows = await Task.Run(() => _stockService.GetRows());
            SetRows(rows, selectedRow.ProductId, selectedRow.WarehouseId);
        }, "Не вдалося зберегти мінімальну норму запасу. Перевірте з'єднання і спробуйте ще раз.");
    }

    private void SetRows(
        IReadOnlyList<StockBalanceRowDto> rows,
        int? selectedProductId = null,
        int? selectedWarehouseId = null)
    {
        _allRows.Clear();
        foreach (var row in rows)
        {
            _allRows.Add(new StockBalanceRowItem(
                ProductId: row.ProductId,
                WarehouseId: row.WarehouseId,
                ProductName: row.ProductName,
                WarehouseName: row.WarehouseName,
                Quantity: row.Quantity,
                MinThreshold: row.MinThreshold,
                UnitDisplay: FormatUnit(row.Unit),
                IsLow: row.IsLow));
        }

        ApplyFilter();
        if (selectedProductId.HasValue && selectedWarehouseId.HasValue)
        {
            SelectedRow = FilteredRows.FirstOrDefault(item =>
                item.ProductId == selectedProductId.Value && item.WarehouseId == selectedWarehouseId.Value);
        }
    }

    private void ApplyFilter()
    {
        var query = SearchText.Trim();
        var filterByWarehouse = SelectedWarehouse is { Id: > 0 };
        var targetWarehouse = SelectedWarehouse?.Name;

        var filtered = _allRows.Where(item =>
            (string.IsNullOrEmpty(query) ||
             item.ProductName.Contains(query, StringComparison.OrdinalIgnoreCase)) &&
            (!filterByWarehouse ||
             string.Equals(item.WarehouseName, targetWarehouse, StringComparison.OrdinalIgnoreCase)) &&
            (!OnlyCritical || item.IsLow)
        ).ToList();

        FilteredRows.Clear();
        foreach (var item in filtered)
        {
            FilteredRows.Add(item);
        }

        OnPropertyChanged(nameof(IsEmpty));
    }

    internal static string FormatUnit(string? unit) => unit?.ToLowerInvariant() switch
    {
        "piece" => "шт.",
        "kg" => "кг",
        "liter" => "л",
        _ => unit ?? "шт."
    };
}

public sealed record StockBalanceRowItem(
    string ProductName,
    string WarehouseName,
    int Quantity,
    int MinThreshold,
    string UnitDisplay,
    bool IsLow,
    int ProductId = 0,
    int WarehouseId = 0)
{
    public string QuantityDisplay => IsLow
        ? $"{Quantity} {UnitDisplay} \u26A0"
        : $"{Quantity} {UnitDisplay}";

    public string MinThresholdDisplay => $"{MinThreshold} {UnitDisplay}";

    public string StatusText => IsLow ? "\u26A0 Критично" : "\u2022 В нормі";
}

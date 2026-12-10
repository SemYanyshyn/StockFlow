using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Warehouses;
using StockFlow.Domain;
using StockFlow.UI.Services;
using StockFlow.UI.ViewModels;
using Xunit;

namespace StockFlow.Tests;

public sealed class ReportsViewModelTests
{
    [Fact]
    public async Task GenerateReportAsync_InvalidPeriod_ShowsValidationMessageWithoutErrorLog()
    {
        const string expectedMessage = "Дата початку не може бути пізнішою за кінцеву дату.";
        var logger = new FakeLogger<ReportsViewModel>();
        var viewModel = new ReportsViewModel(
            new StockReportingQueryService(
                new EmptyStockReportingQueryRepository(),
                NullLogger<StockReportingQueryService>.Instance),
            new WarehouseService(
                new EmptyWarehouseRepository(),
                new AdminUserContext(),
                NullLogger<WarehouseService>.Instance),
            new NoOpReportFileDialog(),
            logger);

        await viewModel.LoadAsync();
        viewModel.SelectedReportType = "Рух товару за період";
        viewModel.DateFrom = new DateTime(2026, 11, 14);
        viewModel.DateTo = new DateTime(2026, 11, 13);

        await viewModel.GenerateReportCommand.ExecuteAsync(null);

        Assert.Equal(expectedMessage, viewModel.ErrorMessage);
        Assert.Empty(logger.At(LogLevel.Error));
        Assert.False(viewModel.IsBusy);
    }

    private sealed class EmptyStockReportingQueryRepository : IStockReportingQueryRepository
    {
        public IReadOnlyList<StockBalanceQueryRow> GetStockBalances(int? warehouseId = null) => [];

        public IReadOnlyList<MovementSummaryQueryRow> GetMovementSummary(
            DateTime? dateFrom,
            DateTime? dateTo,
            int? warehouseId = null) => [];
    }

    private sealed class EmptyWarehouseRepository : IWarehouseRepository
    {
        public IReadOnlyList<Warehouse> GetAll() => [];
        public int Add(Warehouse warehouse) => throw new NotSupportedException();
        public bool Update(Warehouse warehouse) => throw new NotSupportedException();
        public bool Delete(int id) => throw new NotSupportedException();
    }

    private sealed class AdminUserContext : ICurrentUserContext
    {
        public User CurrentUser { get; } = new() { Role = UserRole.Admin };
    }

    private sealed class NoOpReportFileDialog : IReportFileDialog
    {
        public string? ShowCsvSaveDialog(string fileName) => null;
    }
}

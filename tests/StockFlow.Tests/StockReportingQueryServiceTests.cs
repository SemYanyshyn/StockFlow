using System.Net.Sockets;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.DataAccess;
using StockFlow.UI.ViewModels;
using Npgsql;
using Xunit;

namespace StockFlow.Tests;

public sealed class StockReportingQueryServiceTests
{
    [Fact]
    public void GetMovementSummary_ПеревернутийПеріод_КидаєValidationExceptionБезВикликівРепозиторію()
    {
        var repository = new FakeStockReportingQueryRepository();
        var logger = new FakeLogger<StockReportingQueryService>();
        var service = new StockReportingQueryService(repository, logger);

        var error = Assert.Throws<ValidationException>(() =>
            service.GetMovementSummary(new DateTime(2026, 11, 14), new DateTime(2026, 11, 13)));

        Assert.Equal("Дата початку не може бути пізнішою за кінцеву дату.", error.Message);
        Assert.Equal(0, repository.Calls);
        Assert.Single(logger.At(LogLevel.Warning));
        Assert.Empty(logger.At(LogLevel.Error));
    }

    [Fact]
    public void GetMovementSummary_ОдинДень_ВключаєРухО2359()
    {
        var date = new DateTime(2026, 11, 13);
        var repository = new FakeStockReportingQueryRepository();
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 1", 5, true, date.AddHours(23).AddMinutes(59)));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var summary = service.GetMovementSummary(date, date);

        var row = Assert.Single(summary);
        Assert.Equal(5, row.IncomingQuantity);
        Assert.Equal(1, repository.Calls);
    }

    [Fact]
    public void GetMovementSummary_ПочатокТаОстанняМікросекунда_ВключаєОбидваРухи()
    {
        var dateFrom = new DateTime(2026, 11, 12);
        var dateTo = new DateTime(2026, 11, 13);
        var repository = new FakeStockReportingQueryRepository();
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 1", 4, true, dateFrom));
        repository.Movements.Add(new Movement(
            "Сир", "кг", "Склад 1", 6, true,
            dateTo.AddDays(1).AddMicroseconds(-1)));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var row = Assert.Single(service.GetMovementSummary(dateFrom, dateTo));

        Assert.Equal(10, row.IncomingQuantity);
    }

    [Fact]
    public void GetMovementSummary_РухПозамежамиПеріоду_ВиключаєОбидваРухи()
    {
        var dateFrom = new DateTime(2026, 11, 12);
        var dateTo = new DateTime(2026, 11, 13);
        var repository = new FakeStockReportingQueryRepository();
        repository.Movements.Add(new Movement(
            "Сир", "кг", "Склад 1", 4, true,
            dateFrom.AddDays(-1).AddHours(23).AddMinutes(59).AddSeconds(59)));
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 1", 6, true, dateTo.AddDays(1)));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var summary = service.GetMovementSummary(dateFrom, dateTo);

        Assert.Empty(summary);
    }

    [Fact]
    public void GetMovementSummary_ПеріодБезРухів_ПовертаєПорожнійРезультат()
    {
        var repository = new FakeStockReportingQueryRepository();
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var summary = service.GetMovementSummary(new DateTime(2026, 11, 12), new DateTime(2026, 11, 13));

        Assert.Empty(summary);
        Assert.Equal(1, repository.Calls);
    }

    [Fact]
    public void GetMovementSummary_ДваСклади_ГрупуєЗаТоваромІСкладомІПовертаєТочніПідсумки()
    {
        var date = new DateTime(2026, 11, 13);
        var repository = new FakeStockReportingQueryRepository();
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 1", 10, true, date.AddHours(9)));
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 1", 2, false, date.AddHours(10)));
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 2", 7, true, date.AddHours(11)));
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 2", 3, false, date.AddHours(12)));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var summary = service.GetMovementSummary(date, date);

        Assert.Equal(2, summary.Count);
        var firstWarehouse = Assert.Single(summary, row => row.WarehouseName == "Склад 1");
        var secondWarehouse = Assert.Single(summary, row => row.WarehouseName == "Склад 2");
        Assert.Equal((10, 2, 8), (
            firstWarehouse.IncomingQuantity,
            firstWarehouse.OutgoingQuantity,
            firstWarehouse.CurrentBalance));
        Assert.Equal((7, 3, 4), (
            secondWarehouse.IncomingQuantity,
            secondWarehouse.OutgoingQuantity,
            secondWarehouse.CurrentBalance));
    }

    [Fact]
    public void GetMovementReport_ФільтруєСкладІПовертаєПідсумкиЗаСкладом()
    {
        var date = new DateTime(2026, 11, 13);
        var repository = new FakeStockReportingQueryRepository();
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 1", 10, true, date.AddHours(9), WarehouseId: 1));
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 1", 2, false, date.AddHours(10), WarehouseId: 1));
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 2", 7, true, date.AddHours(11), WarehouseId: 2));
        repository.Movements.Add(new Movement("Сир", "кг", "Склад 2", 3, false, date.AddHours(12), WarehouseId: 2));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var report = service.GetMovementReport(date, date, warehouseId: 2);

        Assert.Equal(2, repository.LastMovementWarehouseId);
        var row = Assert.Single(report.Rows);
        var total = Assert.Single(report.WarehouseTotals);
        Assert.Equal("Склад 2", row.WarehouseName);
        Assert.Equal((7, 3, 4), (total.IncomingQuantity, total.OutgoingQuantity, total.CurrentBalance));
    }

    [Fact]
    public void GetMovementReport_УсіСклади_РахуєПідсумкиОкремоЗаСкладомТаОдиницею()
    {
        var date = new DateTime(2026, 11, 13);
        var repository = new FakeStockReportingQueryRepository();
        repository.Movements.Add(new Movement("Сир", "kg", "Склад 1", 10, true, date, WarehouseId: 1));
        repository.Movements.Add(new Movement("Молоко", "liter", "Склад 1", 4, true, date, WarehouseId: 1, ProductId: 2));
        repository.Movements.Add(new Movement("Сир", "kg", "Склад 2", 7, true, date, WarehouseId: 2));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var report = service.GetMovementReport(date, date);

        Assert.Equal(3, report.Rows.Count);
        Assert.Equal(3, report.WarehouseTotals.Count);
        Assert.Contains(report.WarehouseTotals, total =>
            total.WarehouseId == 1 && total.Unit == "kg" && total.IncomingQuantity == 10);
        Assert.Contains(report.WarehouseTotals, total =>
            total.WarehouseId == 1 && total.Unit == "liter" && total.IncomingQuantity == 4);
        Assert.Contains(report.WarehouseTotals, total =>
            total.WarehouseId == 2 && total.Unit == "kg" && total.IncomingQuantity == 7);
    }

    [Fact]
    public void GetMovementSummary_БагатоденнийОстаннійДень_ВключаєРухО2359()
    {
        var dateFrom = new DateTime(2026, 11, 10);
        var dateTo = new DateTime(2026, 11, 12);
        var repository = new FakeStockReportingQueryRepository();
        repository.Movements.Add(new Movement(
            "Сир", "кг", "Склад 1", 9, true,
            dateTo.AddHours(23).AddMinutes(59)));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var row = Assert.Single(service.GetMovementSummary(dateFrom, dateTo));

        Assert.Equal(9, row.IncomingQuantity);
    }

    [Theory]
    [InlineData(5, 5, false)]
    [InlineData(0, 0, false)]
    [InlineData(4, 5, true)]
    public void GetStockBalances_ПорігІКількість_ПовертаєОчікуванийСтанНизькогоЗапасу(
        int quantity,
        int minThreshold,
        bool expectedIsLow)
    {
        var repository = new FakeStockReportingQueryRepository();
        repository.Balances.Add(new StockBalanceQueryRow(
            1, "Сир", "кг", 1, "Склад 1", quantity, minThreshold));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var balance = Assert.Single(service.GetStockBalances());

        Assert.Equal(expectedIsLow, balance.IsLow);
    }

    [Fact]
    public void GetStockBalances_УсіСклади_ПовертаєСумуПоТовару()
    {
        var repository = new FakeStockReportingQueryRepository();
        repository.Balances.Add(new StockBalanceQueryRow(1, "Сир", "kg", 1, "Склад 1", 2, 4));
        repository.Balances.Add(new StockBalanceQueryRow(1, "Сир", "kg", 2, "Склад 2", 3, 2));
        repository.Balances.Add(new StockBalanceQueryRow(2, "Молоко", "liter", 1, "Склад 1", 4, 0));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var balances = service.GetStockBalances();

        Assert.Equal(2, balances.Count);
        var cheese = Assert.Single(balances, row => row.ProductId == 1);
        Assert.Equal("Усі склади", cheese.WarehouseName);
        Assert.Null(cheese.WarehouseId);
        Assert.Equal((5, 6, true), (cheese.Quantity, cheese.MinThreshold, cheese.IsLow));
        Assert.Null(repository.LastBalanceWarehouseId);
    }

    [Fact]
    public void GetStockBalances_КонкретнийСклад_ЗалишаєЙогоРядкиБезАгрегації()
    {
        var repository = new FakeStockReportingQueryRepository();
        repository.Balances.Add(new StockBalanceQueryRow(1, "Сир", "kg", 1, "Склад 1", 2, 4));
        repository.Balances.Add(new StockBalanceQueryRow(1, "Сир", "kg", 2, "Склад 2", 3, 2));
        var service = new StockReportingQueryService(repository, NullLogger<StockReportingQueryService>.Instance);

        var balance = Assert.Single(service.GetStockBalances(2));

        Assert.Equal(2, repository.LastBalanceWarehouseId);
        Assert.Equal("Склад 2", balance.WarehouseName);
        Assert.Equal((3, 2), (balance.Quantity, balance.MinThreshold));
    }

    [Fact]
    public void GetUserFacingErrorMessage_ПомилкаПідключенняПовертаєУкраїнськийТекст()
    {
        var message = ViewModelBase.GetUserFacingErrorMessage(
            new NpgsqlException("connection timed out"),
            "Не вдалося завантажити дані.");

        Assert.Equal(ViewModelBase.DatabaseUnavailableMessage, message);
    }

    [Fact]
    public void GetUserFacingErrorMessage_ПомилкаSocketПовертаєУкраїнськийТекст()
    {
        var message = ViewModelBase.GetUserFacingErrorMessage(
            new SocketException(),
            "Не вдалося завантажити дані.");

        Assert.Equal(ViewModelBase.DatabaseUnavailableMessage, message);
    }

    [Fact]
    public void GetUserFacingErrorMessage_ЗвичайнаПомилкаЗалишаєРезервнийТекст()
    {
        const string fallback = "Не вдалося завантажити дані.";
        var message = ViewModelBase.GetUserFacingErrorMessage(new InvalidOperationException(), fallback);

        Assert.Equal(fallback, message);
    }

    private sealed class FakeStockReportingQueryRepository : IStockReportingQueryRepository
    {
        public List<StockBalanceQueryRow> Balances { get; } = [];
        public List<Movement> Movements { get; } = [];
        public int Calls { get; private set; }
        public int? LastBalanceWarehouseId { get; private set; }
        public int? LastMovementWarehouseId { get; private set; }

        public IReadOnlyList<StockBalanceQueryRow> GetStockBalances(int? warehouseId = null)
        {
            LastBalanceWarehouseId = warehouseId;
            return warehouseId.HasValue
                ? Balances.Where(balance => balance.WarehouseId == warehouseId.Value).ToArray()
                : Balances;
        }

        public IReadOnlyList<MovementSummaryQueryRow> GetMovementSummary(
            DateTime? dateFrom,
            DateTime? dateTo,
            int? warehouseId = null)
        {
            Calls++;
            LastMovementWarehouseId = warehouseId;
            var from = dateFrom?.Date;
            var toExclusive = dateTo?.Date.AddDays(1);
            var included = Movements.Where(movement =>
                (!from.HasValue || movement.MovementDate >= from.Value) &&
                (!toExclusive.HasValue || movement.MovementDate < toExclusive.Value) &&
                (!warehouseId.HasValue || movement.WarehouseId == warehouseId.Value));

            return included
                .GroupBy(movement => (
                    movement.ProductId,
                    movement.ProductName,
                    movement.Unit,
                    movement.WarehouseId,
                    movement.WarehouseName))
                .Select(group => new MovementSummaryQueryRow(
                    ProductId: group.Key.ProductId,
                    ProductName: group.Key.ProductName,
                    Unit: group.Key.Unit,
                    WarehouseId: group.Key.WarehouseId,
                    WarehouseName: group.Key.WarehouseName,
                    IncomingQuantity: group.Where(movement => movement.IsIncoming).Sum(movement => movement.Quantity),
                    OutgoingQuantity: group.Where(movement => !movement.IsIncoming).Sum(movement => movement.Quantity),
                    CurrentBalance:
                        group.Where(movement => movement.IsIncoming).Sum(movement => movement.Quantity) -
                        group.Where(movement => !movement.IsIncoming).Sum(movement => movement.Quantity)))
                .ToArray();
        }
    }

    private sealed record Movement(
        string ProductName,
        string Unit,
        string WarehouseName,
        int Quantity,
        bool IsIncoming,
        DateTime MovementDate,
        int WarehouseId = 1,
        int ProductId = 1);
}

namespace StockFlow.DataAccess;

public sealed record StockBalanceQueryRow(
    int ProductId,
    string ProductName,
    string Unit,
    int WarehouseId,
    string WarehouseName,
    int Quantity,
    int MinThreshold);

public sealed record MovementSummaryQueryRow(
    int ProductId,
    string ProductName,
    string Unit,
    int WarehouseId,
    string WarehouseName,
    int IncomingQuantity,
    int OutgoingQuantity,
    int CurrentBalance);

public interface IStockReportingQueryRepository
{
    IReadOnlyList<StockBalanceQueryRow> GetStockBalances(int? warehouseId = null);
    IReadOnlyList<MovementSummaryQueryRow> GetMovementSummary(
        DateTime? dateFrom,
        DateTime? dateTo,
        int? warehouseId = null);
}

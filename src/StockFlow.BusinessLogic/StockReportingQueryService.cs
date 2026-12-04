using System;
using System.Collections.Generic;
using StockFlow.BusinessLogic.Products;
using StockFlow.DataAccess;

namespace StockFlow.BusinessLogic;

public sealed record StockBalanceDto(
    int ProductId,
    string ProductName,
    string Unit,
    int? WarehouseId,
    string WarehouseName,
    int Quantity,
    int MinThreshold,
    bool IsLow);

public sealed record MovementReportDto(
    int ProductId,
    string ProductName,
    string Unit,
    int WarehouseId,
    string WarehouseName,
    int IncomingQuantity,
    int OutgoingQuantity,
    int CurrentBalance);

public sealed record WarehouseMovementTotalDto(
    int WarehouseId,
    string WarehouseName,
    string Unit,
    int IncomingQuantity,
    int OutgoingQuantity,
    int CurrentBalance);

public sealed record MovementReportData(
    IReadOnlyList<MovementReportDto> Rows,
    IReadOnlyList<WarehouseMovementTotalDto> WarehouseTotals);

public sealed class StockReportingQueryService
{
    private readonly IStockReportingQueryRepository _repository;

    public StockReportingQueryService(IStockReportingQueryRepository repository)
    {
        _repository = repository ?? throw new ArgumentNullException(nameof(repository));
    }

    public IReadOnlyList<StockBalanceDto> GetStockBalances(int? warehouseId = null)
    {
        ValidateWarehouseId(warehouseId);
        var rows = _repository.GetStockBalances(warehouseId);
        if (!warehouseId.HasValue)
        {
            return rows
                .GroupBy(row => new { row.ProductId, row.ProductName, row.Unit })
                .Select(group =>
                {
                    var quantity = group.Sum(row => row.Quantity);
                    var minThreshold = group.Sum(row => row.MinThreshold);
                    return new StockBalanceDto(
                        ProductId: group.Key.ProductId,
                        ProductName: group.Key.ProductName,
                        Unit: group.Key.Unit,
                        WarehouseId: null,
                        WarehouseName: "Усі склади",
                        Quantity: quantity,
                        MinThreshold: minThreshold,
                        IsLow: StockService.IsBelowThreshold(quantity, minThreshold));
                })
                .OrderBy(row => row.ProductName, StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }

        var result = new List<StockBalanceDto>(rows.Count);
        foreach (var row in rows)
        {
            result.Add(new StockBalanceDto(
                ProductId: row.ProductId,
                ProductName: row.ProductName,
                Unit: row.Unit,
                WarehouseId: row.WarehouseId,
                WarehouseName: row.WarehouseName,
                Quantity: row.Quantity,
                MinThreshold: row.MinThreshold,
                IsLow: StockService.IsBelowThreshold(row.Quantity, row.MinThreshold)));
        }

        return result;
    }

    public IReadOnlyList<MovementReportDto> GetMovementSummary(
        DateTime? dateFrom,
        DateTime? dateTo,
        int? warehouseId = null) =>
        GetMovementReport(dateFrom, dateTo, warehouseId).Rows;

    public MovementReportData GetMovementReport(
        DateTime? dateFrom,
        DateTime? dateTo,
        int? warehouseId = null)
    {
        var from = dateFrom?.Date;
        var to = dateTo?.Date;
        if (from.HasValue && to.HasValue && from.Value > to.Value)
            throw new ValidationException("Дата початку не може бути пізнішою за кінцеву дату.");

        ValidateWarehouseId(warehouseId);
        var rows = _repository.GetMovementSummary(from, to, warehouseId);
        var result = new List<MovementReportDto>(rows.Count);
        foreach (var row in rows)
        {
            result.Add(new MovementReportDto(
                ProductId: row.ProductId,
                ProductName: row.ProductName,
                Unit: row.Unit,
                WarehouseId: row.WarehouseId,
                WarehouseName: row.WarehouseName,
                IncomingQuantity: row.IncomingQuantity,
                OutgoingQuantity: row.OutgoingQuantity,
                CurrentBalance: row.CurrentBalance));
        }

        var totals = result
            .GroupBy(row => new { row.WarehouseId, row.WarehouseName, row.Unit })
            .Select(group => new WarehouseMovementTotalDto(
                WarehouseId: group.Key.WarehouseId,
                WarehouseName: group.Key.WarehouseName,
                Unit: group.Key.Unit,
                IncomingQuantity: group.Sum(row => row.IncomingQuantity),
                OutgoingQuantity: group.Sum(row => row.OutgoingQuantity),
                CurrentBalance: group.Sum(row => row.CurrentBalance)))
            .OrderBy(total => total.WarehouseName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(total => total.Unit, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new MovementReportData(result, totals);
    }

    private static void ValidateWarehouseId(int? warehouseId)
    {
        if (warehouseId is <= 0)
            throw new ValidationException("Некоректний ідентифікатор складу.");
    }
}

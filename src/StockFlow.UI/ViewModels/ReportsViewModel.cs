using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.Domain;
using StockFlow.UI.Services;

namespace StockFlow.UI.ViewModels;

public class ReportsViewModel : ViewModelBase
{
    private const string StockReportType = "Залишки";
    private const string MovementReportType = "Рух товару за період";

    private readonly StockReportingQueryService _queryService;
    private readonly WarehouseService _warehouseService;
    private readonly IReportFileDialog _reportFileDialog;
    private Task? _loadTask;
    private string _selectedReportType = StockReportType;
    private Warehouse? _selectedWarehouse;
    private DateTime? _dateFrom = DateTime.Today.AddMonths(-1);
    private DateTime? _dateTo = DateTime.Today;

    public ObservableCollection<string> ReportTypes { get; } = new()
    {
        StockReportType,
        MovementReportType
    };

    public ObservableCollection<Warehouse> Warehouses { get; } = new();
    public ObservableCollection<StockBalanceRowItem> StockRows { get; } = new();
    public ObservableCollection<MovementReportRowItem> MovementRows { get; } = new();
    public ObservableCollection<WarehouseMovementTotalRowItem> MovementTotals { get; } = new();
    public bool CanEditReport => !IsBusy;

    public IAsyncRelayCommand GenerateReportCommand { get; }
    public IAsyncRelayCommand ExportCsvCommand { get; }

    public string SelectedReportType
    {
        get => _selectedReportType;
        set
        {
            if (!string.IsNullOrEmpty(value) && SetProperty(ref _selectedReportType, value))
            {
                OnPropertyChanged(nameof(IsStockReport));
                OnPropertyChanged(nameof(IsMovementReport));
                OnPropertyChanged(nameof(IsPeriodVisible));
            }
        }
    }

    public Warehouse? SelectedWarehouse
    {
        get => _selectedWarehouse;
        set => SetProperty(ref _selectedWarehouse, value);
    }

    public bool IsStockReport => SelectedReportType == StockReportType;
    public bool IsMovementReport => SelectedReportType == MovementReportType;
    public bool IsPeriodVisible => IsMovementReport;

    public DateTime? DateFrom
    {
        get => _dateFrom;
        set => SetProperty(ref _dateFrom, value);
    }

    public DateTime? DateTo
    {
        get => _dateTo;
        set => SetProperty(ref _dateTo, value);
    }

    public ReportsViewModel(
        StockReportingQueryService queryService,
        WarehouseService warehouseService,
        IReportFileDialog reportFileDialog,
        ILogger<ReportsViewModel> logger) : base(logger)
    {
        _queryService = queryService;
        _warehouseService = warehouseService;
        _reportFileDialog = reportFileDialog;
        GenerateReportCommand = new AsyncRelayCommand(GenerateReportAsync, () => !IsBusy);
        ExportCsvCommand = new AsyncRelayCommand(ExportCsvAsync, () => !IsBusy);

        Warehouses.Add(new Warehouse { Id = 0, Name = "Усі склади" });
        _selectedWarehouse = Warehouses[0];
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
        OnPropertyChanged(nameof(CanEditReport));
        GenerateReportCommand.NotifyCanExecuteChanged();
        ExportCsvCommand.NotifyCanExecuteChanged();
    }

    private async Task LoadDataAsync()
    {
        try
        {
            await RunSafeAsync(async () =>
            {
                ErrorMessage = string.Empty;
                var warehouses = await Task.Run(_warehouseService.GetAll);
                Warehouses.Clear();
                Warehouses.Add(new Warehouse { Id = 0, Name = "Усі склади" });
                foreach (var warehouse in warehouses)
                    Warehouses.Add(warehouse);

                SelectedWarehouse = Warehouses[0];
                await GenerateReportCoreAsync();
            }, "Не вдалося завантажити звіт. Перевірте з'єднання і спробуйте ще раз.");
        }
        finally
        {
            _loadTask = null;
        }
    }

    private async Task GenerateReportAsync()
    {
        if (IsBusy)
            return;

        await RunSafeAsync(async () =>
        {
            ErrorMessage = string.Empty;
            await GenerateReportCoreAsync();
        }, "Не вдалося сформувати звіт. Перевірте з'єднання і спробуйте ще раз.");
    }

    private async Task GenerateReportCoreAsync()
    {
        var warehouseId = SelectedWarehouse is { Id: > 0 } warehouse ? warehouse.Id : (int?)null;

        if (IsStockReport)
        {
            var balances = await Task.Run(() => _queryService.GetStockBalances(warehouseId));
            StockRows.Clear();
            MovementRows.Clear();
            MovementTotals.Clear();
            foreach (var row in balances)
            {
                StockRows.Add(new StockBalanceRowItem(
                    ProductName: row.ProductName,
                    WarehouseName: row.WarehouseName,
                    Quantity: row.Quantity,
                    MinThreshold: row.MinThreshold,
                    UnitDisplay: StockBalancesViewModel.FormatUnit(row.Unit),
                    IsLow: row.IsLow,
                    ProductId: row.ProductId,
                    WarehouseId: row.WarehouseId ?? 0));
            }
        }
        else
        {
            var report = await Task.Run(() => _queryService.GetMovementReport(DateFrom, DateTo, warehouseId));
            StockRows.Clear();
            MovementRows.Clear();
            MovementTotals.Clear();
            foreach (var row in report.Rows)
            {
                var unit = StockBalancesViewModel.FormatUnit(row.Unit);
                MovementRows.Add(new MovementReportRowItem(
                    ProductName: row.ProductName,
                    WarehouseName: row.WarehouseName,
                    IncomingDisplay: $"+{row.IncomingQuantity} {unit}",
                    OutgoingDisplay: $"-{row.OutgoingQuantity} {unit}",
                    BalanceDisplay: $"{row.CurrentBalance} {unit}"));
            }

            foreach (var total in report.WarehouseTotals)
            {
                var unit = StockBalancesViewModel.FormatUnit(total.Unit);
                MovementTotals.Add(new WarehouseMovementTotalRowItem(
                    WarehouseName: total.WarehouseName,
                    UnitDisplay: unit,
                    IncomingDisplay: $"+{total.IncomingQuantity} {unit}",
                    OutgoingDisplay: $"-{total.OutgoingQuantity} {unit}",
                    BalanceDisplay: $"{total.CurrentBalance} {unit}"));
            }
        }
    }

    private Task ExportCsvAsync() =>
        RunSafeAsync(() =>
        {
            ErrorMessage = string.Empty;
            var fileName = _reportFileDialog.ShowCsvSaveDialog(
                IsStockReport
                    ? $"stock_report_{DateTime.Today:yyyy-MM-dd}.csv"
                    : $"movements_report_{DateTime.Today:yyyy-MM-dd}.csv");
            if (fileName is null)
                return Task.CompletedTask;

            var sb = new StringBuilder();
            if (IsStockReport)
            {
                sb.AppendLine("Товар;Склад;Поточний залишок;Мін. норма;Статус");
                foreach (var row in StockRows)
                    sb.AppendLine($"{Escape(row.ProductName)};{Escape(row.WarehouseName)};{Escape(row.QuantityDisplay)};{Escape(row.MinThresholdDisplay)};{Escape(row.StatusText)}");
            }
            else
            {
                sb.AppendLine("Товар;Склад;Надходження;Списання;Залишок");
                foreach (var row in MovementRows)
                    sb.AppendLine($"{Escape(row.ProductName)};{Escape(row.WarehouseName)};{Escape(row.IncomingDisplay)};{Escape(row.OutgoingDisplay)};{Escape(row.BalanceDisplay)}");

                sb.AppendLine();
                sb.AppendLine("Підсумки за складами;Одиниця;Надходження;Списання;Залишок");
                foreach (var total in MovementTotals)
                    sb.AppendLine($"{Escape(total.WarehouseName)};{Escape(total.UnitDisplay)};{Escape(total.IncomingDisplay)};{Escape(total.OutgoingDisplay)};{Escape(total.BalanceDisplay)}");
            }

            File.WriteAllText(fileName, sb.ToString(), new UTF8Encoding(true));
            return Task.CompletedTask;
        }, "Не вдалося експортувати звіт у CSV. Перевірте з'єднання і спробуйте ще раз.");

    private static string Escape(string value) =>
        $"\"{value.Replace("\"", "\"\"")}\"";
}

public sealed record MovementReportRowItem(
    string ProductName,
    string WarehouseName,
    string IncomingDisplay,
    string OutgoingDisplay,
    string BalanceDisplay);

public sealed record WarehouseMovementTotalRowItem(
    string WarehouseName,
    string UnitDisplay,
    string IncomingDisplay,
    string OutgoingDisplay,
    string BalanceDisplay);

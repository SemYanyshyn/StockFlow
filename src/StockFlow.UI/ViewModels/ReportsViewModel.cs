using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.Domain;

namespace StockFlow.UI.ViewModels;

public class ReportsViewModel : ViewModelBase
{
    private const string StockReportType = "Залишки";
    private const string MovementReportType = "Рух товару за період";

    private readonly StockReportingQueryService _queryService;
    private readonly WarehouseService _warehouseService;
    private Task? _loadTask;
    private bool _isBusy;
    private string _selectedReportType = StockReportType;
    private Warehouse? _selectedWarehouse;
    private DateTime? _dateFrom = DateTime.Today.AddMonths(-1);
    private DateTime? _dateTo = DateTime.Today;
    private string _errorMessage = string.Empty;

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

    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanEditReport));
                GenerateReportCommand.NotifyCanExecuteChanged();
                ExportCsvCommand.NotifyCanExecuteChanged();
            }
        }
    }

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

    public string ErrorMessage
    {
        get => _errorMessage;
        private set => SetProperty(ref _errorMessage, value);
    }

    public IAsyncRelayCommand GenerateReportCommand { get; }
    public IRelayCommand ExportCsvCommand { get; }

    public ReportsViewModel(
        StockReportingQueryService queryService,
        WarehouseService warehouseService)
    {
        _queryService = queryService;
        _warehouseService = warehouseService;
        GenerateReportCommand = new AsyncRelayCommand(GenerateReportAsync, () => !IsBusy);
        ExportCsvCommand = new RelayCommand(ExportCsv, () => !IsBusy);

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

    private async Task LoadDataAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            ErrorMessage = string.Empty;
            var warehouses = await Task.Run(_warehouseService.GetAll);
            Warehouses.Clear();
            Warehouses.Add(new Warehouse { Id = 0, Name = "Усі склади" });
            foreach (var warehouse in warehouses)
                Warehouses.Add(warehouse);

            SelectedWarehouse = Warehouses[0];
            await GenerateReportCoreAsync();
        }
        catch (ValidationException error)
        {
            ErrorMessage = error.Message;
        }
        catch (Exception error)
        {
            ErrorMessage = GetUserFacingErrorMessage(error, "Не вдалося завантажити звіт.");
        }
        finally
        {
            IsBusy = false;
            _loadTask = null;
        }
    }

    public async Task GenerateReportAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            ErrorMessage = string.Empty;
            await GenerateReportCoreAsync();
        }
        catch (ValidationException error)
        {
            ErrorMessage = error.Message;
        }
        catch (Exception error)
        {
            ErrorMessage = GetUserFacingErrorMessage(error, "Не вдалося сформувати звіт.");
        }
        finally
        {
            IsBusy = false;
        }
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

    private void ExportCsv()
    {
        try
        {
            ErrorMessage = string.Empty;

            var dialog = new SaveFileDialog
            {
                Filter = "CSV файл (*.csv)|*.csv",
                FileName = IsStockReport
                    ? $"stock_report_{DateTime.Today:yyyy-MM-dd}.csv"
                    : $"movements_report_{DateTime.Today:yyyy-MM-dd}.csv"
            };

            if (dialog.ShowDialog() != true)
                return;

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

            File.WriteAllText(dialog.FileName, sb.ToString(), new UTF8Encoding(true));
        }
        catch (Exception error)
        {
            ErrorMessage = GetUserFacingErrorMessage(error, "Не вдалося експортувати звіт у CSV.");
        }
    }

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

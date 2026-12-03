using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using CommunityToolkit.Mvvm.Input;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.BusinessLogic.Warehouses;
using StockFlow.Domain;

namespace StockFlow.UI.ViewModels;

public class WarehousesViewModel : ViewModelBase
{
    private readonly WarehouseService _warehouseService;
    private readonly ICurrentUserContext _userContext;
    private Task? _loadTask;

    public ObservableCollection<Warehouse> Warehouses { get; } = new();
    public ObservableCollection<Warehouse> FilteredWarehouses { get; } = new();
    public ObservableCollection<string> Locations { get; } = new();

    public bool CanManage => _userContext.IsAuthenticated && _userContext.IsAdmin;
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OpenCreateFormCommand.NotifyCanExecuteChanged();
                OpenEditFormCommand.NotifyCanExecuteChanged();
                CancelFormCommand.NotifyCanExecuteChanged();
                SaveWarehouseCommand.NotifyCanExecuteChanged();
                DeleteWarehouseCommand.NotifyCanExecuteChanged();
            }
        }
    }

    private bool _isBusy;

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value ?? "";
                OnPropertyChanged(nameof(SearchText));
                ApplyFilter();
            }
        }
    }

    private string _selectedLocation = "Усі";
    public string SelectedLocation
    {
        get => _selectedLocation;
        set
        {
            if (_selectedLocation != value)
            {
                _selectedLocation = value ?? "Усі";
                OnPropertyChanged(nameof(SelectedLocation));
                ApplyFilter();
            }
        }
    }

    private bool _isFormOpen;
    public bool IsFormOpen
    {
        get => _isFormOpen;
        set
        {
            _isFormOpen = value;
            OnPropertyChanged(nameof(IsFormOpen));
        }
    }

    private string _formTitle = "";
    public string FormTitle
    {
        get => _formTitle;
        set
        {
            _formTitle = value;
            OnPropertyChanged(nameof(FormTitle));
        }
    }

    private string _formName = "";
    public string FormName
    {
        get => _formName;
        set
        {
            _formName = value;
            OnPropertyChanged(nameof(FormName));
        }
    }

    private string _formAddress = "";
    public string FormAddress
    {
        get => _formAddress;
        set
        {
            _formAddress = value;
            OnPropertyChanged(nameof(FormAddress));
        }
    }

    private string _errorMessage = "";
    public string ErrorMessage
    {
        get => _errorMessage;
        set
        {
            _errorMessage = value;
            OnPropertyChanged(nameof(ErrorMessage));
        }
    }

    private Warehouse? _editingWarehouse;

    public IRelayCommand OpenCreateFormCommand { get; }
    public IRelayCommand<Warehouse> OpenEditFormCommand { get; }
    public IRelayCommand CancelFormCommand { get; }
    public IAsyncRelayCommand SaveWarehouseCommand { get; }
    public IAsyncRelayCommand<Warehouse> DeleteWarehouseCommand { get; }

    public WarehousesViewModel(
        WarehouseService warehouseService,
        ICurrentUserContext userContext)
    {
        _warehouseService = warehouseService;
        _userContext = userContext;

        OpenCreateFormCommand = new RelayCommand(OpenCreateForm, () => CanManage && !IsBusy);
        OpenEditFormCommand = new RelayCommand<Warehouse>(OpenEditForm, w => CanManage && !IsBusy && w is not null);
        CancelFormCommand = new RelayCommand(CancelForm, () => !IsBusy);
        SaveWarehouseCommand = new AsyncRelayCommand(SaveWarehouseAsync, () => CanManage && !IsBusy);
        DeleteWarehouseCommand = new AsyncRelayCommand<Warehouse>(
            DeleteWarehouseAsync,
            w => CanManage && !IsBusy && w is not null);

        _ = LoadAsync();
    }

    public Task LoadAsync()
    {
        if (_loadTask is { IsCompleted: false })
            return _loadTask;

        _loadTask = LoadWarehousesAsync();
        return _loadTask;
    }

    private async Task LoadWarehousesAsync()
    {
        if (IsBusy)
            return;

        IsBusy = true;
        try
        {
            ErrorMessage = "";
            var warehouses = await Task.Run(_warehouseService.GetAll);
            SetWarehouses(warehouses);
        }
        catch (Exception error)
        {
            ErrorMessage = GetUserFacingErrorMessage(error, "Не вдалося завантажити список складів.");
        }
        finally
        {
            IsBusy = false;
            _loadTask = null;
        }
    }

    private async Task RefreshWarehousesAsync()
    {
        var warehouses = await Task.Run(_warehouseService.GetAll);
        SetWarehouses(warehouses);
    }

    private void SetWarehouses(IReadOnlyList<Warehouse> warehouses)
    {
        Warehouses.Clear();
        foreach (var warehouse in warehouses)
            Warehouses.Add(warehouse);

        Locations.Clear();
        Locations.Add("Усі");
        foreach (var city in Warehouses
                     .Select(warehouse => GetCity(warehouse.Address))
                     .Where(city => !string.IsNullOrEmpty(city))
                     .Distinct()
                     .OrderBy(city => city))
        {
            Locations.Add(city);
        }

        if (!Locations.Contains(SelectedLocation))
            SelectedLocation = "Усі";

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var filtered = Warehouses.Where(w =>
            (string.IsNullOrWhiteSpace(SearchText) ||
             w.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
             (w.Address?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) == true)) &&
            (SelectedLocation == "Усі" || GetCity(w.Address) == SelectedLocation)
        ).ToList();

        FilteredWarehouses.Clear();
        foreach (var w in filtered)
            FilteredWarehouses.Add(w);
    }

    private static string GetCity(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return "";
        var parts = address.Split(',', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 0 ? parts[0].Trim() : address.Trim();
    }

    private void OpenCreateForm()
    {
        if (!CanManage || IsBusy)
            return;

        _editingWarehouse = null;
        ErrorMessage = "";
        FormTitle = "Додати склад";
        FormName = "";
        FormAddress = "";
        IsFormOpen = true;
    }

    private void OpenEditForm(Warehouse? warehouse)
    {
        if (warehouse == null || !CanManage || IsBusy) return;
        _editingWarehouse = warehouse;
        ErrorMessage = "";
        FormTitle = "Редагувати склад";
        FormName = warehouse.Name;
        FormAddress = warehouse.Address ?? "";
        IsFormOpen = true;
    }

    private void CancelForm()
    {
        IsFormOpen = false;
        _editingWarehouse = null;
        ErrorMessage = "";
        FormName = "";
        FormAddress = "";
    }

    private async Task SaveWarehouseAsync()
    {
        if (!CanManage || IsBusy)
            return;

        ErrorMessage = "";

        if (string.IsNullOrWhiteSpace(FormName))
        {
            ErrorMessage = "Назва складу обов'язкова.";
            return;
        }

        IsBusy = true;
        try
        {
            var editingWarehouse = _editingWarehouse;
            var name = FormName;
            var address = FormAddress;
            if (editingWarehouse is null)
            {
                await Task.Run(() => _warehouseService.Add(name, address));
            }
            else
            {
                var updatedWarehouse = new Warehouse
                {
                    Id = editingWarehouse.Id,
                    Name = name,
                    Address = address
                };
                await Task.Run(() => _warehouseService.Update(updatedWarehouse));
            }

            CancelForm();
            await RefreshWarehousesAsync();
        }
        catch (ValidationException error)
        {
            ErrorMessage = error.Message;
        }
        catch (InvalidOperationException error)
        {
            ErrorMessage = error.Message;
        }
        catch (Exception error)
        {
            ErrorMessage = GetUserFacingErrorMessage(error, "Не вдалося зберегти склад.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task DeleteWarehouseAsync(Warehouse? warehouse)
    {
        if (warehouse == null || !CanManage || IsBusy) return;

        var result = MessageBox.Show(
            $"Видалити склад «{warehouse.Name}»?",
            "Підтвердження видалення",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result != MessageBoxResult.Yes) return;

        IsBusy = true;
        try
        {
            ErrorMessage = "";
            await Task.Run(() => _warehouseService.Delete(warehouse.Id));
            await RefreshWarehousesAsync();
        }
        catch (InvalidOperationException error)
        {
            ErrorMessage = error.Message;
        }
        catch (Exception error)
        {
            ErrorMessage = GetUserFacingErrorMessage(error, "Не вдалося видалити склад.");
        }
        finally
        {
            IsBusy = false;
        }
    }
}

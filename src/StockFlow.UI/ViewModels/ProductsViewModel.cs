using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.Domain;
using StockFlow.UI.Services;

namespace StockFlow.UI.ViewModels;

public sealed partial class ProductsViewModel : ViewModelBase
{
    private readonly ProductService _productService;
    private readonly CategoryService _categoryService;
    private readonly IConfirmationService _confirmation;
    private readonly ILogger<ProductsViewModel> _logger;
    private IReadOnlyList<Product> _allProducts = Array.Empty<Product>();
    private Dictionary<int, string> _categoryNames = new();

    [ObservableProperty]
    private IReadOnlyList<ProductRow> _products = Array.Empty<ProductRow>();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private CategoryFilterItem? _selectedCategory = CategoryFilterItem.All;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private string _newProductName = string.Empty;

    [ObservableProperty]
    private CategoryFilterItem? _newProductCategory;

    [ObservableProperty]
    private UnitOption? _newProductUnit;

    [ObservableProperty]
    private string? _formErrorMessage;

    [ObservableProperty]
    private bool _isFormOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing), nameof(FormLabel), nameof(SaveButtonText))]
    private int? _editingProductId;

    public ProductsViewModel(
        ProductService productService,
        CategoryService categoryService,
        ICurrentUserContext currentUser,
        IConfirmationService confirmation,
        ILogger<ProductsViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(productService);
        ArgumentNullException.ThrowIfNull(categoryService);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(confirmation);
        ArgumentNullException.ThrowIfNull(logger);
        _productService = productService;
        _categoryService = categoryService;
        _confirmation = confirmation;
        _logger = logger;
        CanManage = currentUser.IsAdmin;
    }

    public bool CanManage { get; }

    public bool IsEditing => EditingProductId is not null;

    public string FormLabel => IsEditing ? "Редагування товару" : "Новий товар";

    public string SaveButtonText => IsEditing ? "Зберегти" : "Додати";

    public ObservableCollection<CategoryFilterItem> Categories { get; } = new() { CategoryFilterItem.All };

    public ObservableCollection<CategoryFilterItem> ProductCategories { get; } = new();

    public IReadOnlyList<UnitOption> Units => UnitOption.All;

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    partial void OnSelectedCategoryChanged(CategoryFilterItem? value) => ApplyFilter();

    [RelayCommand]
    private async Task LoadAsync()
    {
        ErrorMessage = null;
        await ExecuteSafelyAsync(async () =>
        {
            var (products, categories) = await Task.Run(() => (_productService.GetAll(), _categoryService.GetAll()));
            _allProducts = products;
            _categoryNames = categories.ToDictionary(category => category.Id, category => category.Name);
            RefreshCategories(categories);
        }, error =>
        {
            ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "завантаження товарів і категорій", error);
            _allProducts = Array.Empty<Product>();
            ErrorMessage = DataErrorText.From(error);
        });

        ApplyFilter();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        FormErrorMessage = null;
        var saved = await ExecuteSafelyAsync(async () =>
        {
            var name = NewProductName;
            var categoryId = NewProductCategory?.Id;
            var unit = NewProductUnit?.Unit;
            var editingId = EditingProductId;
            if (editingId is null)
            {
                await Task.Run(() => _productService.Add(name, categoryId, unit));
            }
            else
            {
                await Task.Run(() => _productService.Update(editingId.Value, name, categoryId, unit));
            }

            CloseForm();
        }, error =>
        {
            if (error is ValidationException validationError)
            {
                FormErrorMessage = validationError.Message;
                return;
            }

            if (EditingProductId is { } productId)
            {
                ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "зміна товару", error, productId);
            }
            else
            {
                ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "додавання товару", error);
            }

            FormErrorMessage = DataErrorText.From(error);
        });
        if (!saved)
        {
            return;
        }

        await LoadAsync();
    }

    [RelayCommand]
    private void OpenAddForm()
    {
        CloseForm();
        IsFormOpen = true;
    }

    [RelayCommand]
    private void FilterByCategory(ProductRow row)
    {
        SelectedCategory = Categories.FirstOrDefault(item => item.Id == row.CategoryId) ?? SelectedCategory;
    }

    [RelayCommand]
    private void Edit(ProductRow row)
    {
        var product = _allProducts.FirstOrDefault(item => item.Id == row.Id);
        if (product is null)
        {
            return;
        }

        FormErrorMessage = null;
        EditingProductId = product.Id;
        NewProductName = product.Name;
        NewProductCategory = ProductCategories.FirstOrDefault(item => item.Id == product.CategoryId);
        NewProductUnit = Units.FirstOrDefault(option => option.Unit == product.Unit);
        IsFormOpen = true;
    }

    [RelayCommand]
    private void CancelEdit() => CloseForm();

    private void CloseForm()
    {
        FormErrorMessage = null;
        EditingProductId = null;
        NewProductName = string.Empty;
        NewProductCategory = null;
        NewProductUnit = null;
        IsFormOpen = false;
    }

    [RelayCommand]
    private async Task DeleteAsync(ProductRow row)
    {
        FormErrorMessage = null;
        if (!_confirmation.Confirm($"Видалити товар «{row.Name}»?"))
        {
            return;
        }

        var deleted = await ExecuteSafelyAsync(
            () => Task.Run(() => _productService.Delete(row.Id)),
            error =>
        {
            if (error is ValidationException validationError)
            {
                FormErrorMessage = validationError.Message;
                return;
            }

            ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "видалення товару", error, row.Id);
            FormErrorMessage = DataErrorText.From(error);
        });
        if (!deleted)
        {
            return;
        }

        if (EditingProductId == row.Id)
        {
            CancelEdit();
        }

        await LoadAsync();
    }

    private void RefreshCategories(IEnumerable<Category> categories)
    {
        var selectedId = SelectedCategory?.Id;
        var newProductCategoryId = NewProductCategory?.Id;
        Categories.Clear();
        ProductCategories.Clear();
        Categories.Add(CategoryFilterItem.All);
        foreach (var category in categories)
        {
            var item = new CategoryFilterItem(category.Id, category.Name);
            Categories.Add(item);
            ProductCategories.Add(item);
        }

        SelectedCategory = Categories.FirstOrDefault(item => item.Id == selectedId) ?? CategoryFilterItem.All;
        NewProductCategory = ProductCategories.FirstOrDefault(item => item.Id == newProductCategoryId);
    }

    private void ApplyFilter()
    {
        Products = ProductService.Filter(_allProducts, SelectedCategory?.Id, SearchText)
            .Select(product => new ProductRow(
                product.Id,
                product.Name,
                product.CategoryId,
                _categoryNames.GetValueOrDefault(product.CategoryId, string.Empty),
                UnitOfMeasureText.Short(product.Unit)))
            .ToList();
        IsEmpty = Products.Count == 0 && ErrorMessage is null;
    }
}

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.Domain;
using StockFlow.UI.Services;

namespace StockFlow.UI.ViewModels;

public sealed partial class CategoriesViewModel : ViewModelBase
{
    private readonly CategoryService _categoryService;
    private readonly IConfirmationService _confirmation;
    private readonly ILogger<CategoriesViewModel> _logger;
    private IReadOnlyList<Category> _allCategories = Array.Empty<Category>();

    [ObservableProperty]
    private IReadOnlyList<Category> _categories = Array.Empty<Category>();

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private string _newCategoryName = string.Empty;

    [ObservableProperty]
    private bool _isFormOpen;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing), nameof(FormLabel), nameof(SaveButtonText))]
    private Category? _editingCategory;

    public CategoriesViewModel(
        CategoryService categoryService,
        ICurrentUserContext currentUser,
        IConfirmationService confirmation,
        ILogger<CategoriesViewModel> logger)
    {
        ArgumentNullException.ThrowIfNull(categoryService);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(confirmation);
        ArgumentNullException.ThrowIfNull(logger);
        _categoryService = categoryService;
        _confirmation = confirmation;
        _logger = logger;
        CanManage = currentUser.IsAdmin;
    }

    public bool CanManage { get; }

    public bool IsEditing => EditingCategory is not null;

    public string FormLabel => IsEditing ? "Редагування категорії" : "Нова категорія";

    public string SaveButtonText => IsEditing ? "Зберегти" : "Додати";

    partial void OnSearchTextChanged(string value) => ApplyFilter();

    [RelayCommand]
    private async Task LoadAsync()
    {
        ErrorMessage = null;
        await ExecuteSafelyAsync(
            async () => _allCategories = await Task.Run(() => _categoryService.GetAll()),
            error =>
            {
                ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "завантаження категорій", error);
                _allCategories = Array.Empty<Category>();
                ErrorMessage = DataErrorText.From(error);
            });

        ApplyFilter();
    }

    private void ApplyFilter()
    {
        Categories = CategoryService.Filter(_allCategories, SearchText);
        IsEmpty = Categories.Count == 0 && ErrorMessage is null;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        ErrorMessage = null;
        var saved = await ExecuteSafelyAsync(async () =>
        {
            var name = NewCategoryName;
            var editing = EditingCategory;
            if (editing is null)
            {
                await Task.Run(() => _categoryService.Add(name));
            }
            else
            {
                await Task.Run(() => _categoryService.Update(editing.Id, name));
            }

            CloseForm();
        }, error =>
        {
            if (error is ValidationException validationError)
            {
                ErrorMessage = validationError.Message;
                return;
            }

            if (EditingCategory is { } editedCategory)
            {
                ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "зміна категорії", error, editedCategory.Id);
            }
            else
            {
                ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "додавання категорії", error);
            }

            ErrorMessage = DataErrorText.From(error);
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
    private void Edit(Category category)
    {
        ErrorMessage = null;
        EditingCategory = category;
        NewCategoryName = category.Name;
        IsFormOpen = true;
    }

    [RelayCommand]
    private void CancelEdit() => CloseForm();

    private void CloseForm()
    {
        ErrorMessage = null;
        EditingCategory = null;
        NewCategoryName = string.Empty;
        IsFormOpen = false;
    }

    [RelayCommand]
    private async Task DeleteAsync(Category category)
    {
        ErrorMessage = null;
        if (!_confirmation.Confirm($"Видалити категорію «{category.Name}»?"))
        {
            return;
        }

        var deleted = await ExecuteSafelyAsync(
            () => Task.Run(() => _categoryService.Delete(category.Id)),
            error =>
        {
            if (error is ValidationException validationError)
            {
                ErrorMessage = validationError.Message;
                return;
            }

            ErrorDiagnostics.LogFailure(_logger, LogLevel.Error, "видалення категорії", error, category.Id);
            ErrorMessage = DataErrorText.From(error);
        });
        if (!deleted)
        {
            return;
        }

        if (EditingCategory?.Id == category.Id)
        {
            CancelEdit();
        }

        await LoadAsync();
    }
}

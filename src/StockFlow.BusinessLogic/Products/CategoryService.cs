using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess.Products;
using StockFlow.Domain;

namespace StockFlow.BusinessLogic.Products;

public sealed class CategoryService
{
    public const string AdminOnlyMessage = "Додавати категорії може лише Адміністратор.";
    public const string ManageAdminOnlyMessage = "Змінювати й видаляти категорії може лише Адміністратор.";
    public const string NameRequiredMessage = "Назва категорії обов'язкова.";
    public const string DuplicateNameMessage = "Категорія з такою назвою вже існує.";
    public const string NotFoundMessage = "Категорію не знайдено. Оновіть список.";
    public const string InUseMessage = "Категорію не можна видалити, бо в ній є товари.";
    public static readonly string NameTooLongMessage =
        $"Назва категорії не може бути довшою за {Category.MaxNameLength} символів.";

    private readonly ICategoryRepository _repository;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<CategoryService> _logger;

    public CategoryService(ICategoryRepository repository, ICurrentUserContext currentUser, ILogger<CategoryService> logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(logger);
        _repository = repository;
        _currentUser = currentUser;
        _logger = logger;
    }

    public IReadOnlyList<Category> GetAll() => _repository.GetAll();

    public Category Add(string? name)
    {
        if (!_currentUser.IsAdmin)
        {
            throw Refuse("додати категорію", AdminOnlyMessage);
        }

        var category = CreateValidCategory(0, name);

        try
        {
            category.Id = _repository.Add(category);
        }
        catch (DuplicateNameException)
        {
            throw RefuseDuplicate(category.Name);
        }

        _logger.LogInformation("Категорію {CategoryId} «{CategoryName}» додано. Користувач: {Username}",
            category.Id, category.Name, _currentUser.CurrentUser.Username);
        return category;
    }

    public Category Update(int id, string? name)
    {
        if (!_currentUser.IsAdmin)
        {
            throw Refuse($"змінити категорію {id}", ManageAdminOnlyMessage);
        }

        var category = CreateValidCategory(id, name);

        try
        {
            if (!_repository.Update(category))
            {
                throw RefuseNotFound("змінити", id);
            }
        }
        catch (DuplicateNameException)
        {
            throw RefuseDuplicate(category.Name);
        }

        _logger.LogInformation("Категорію {CategoryId} змінено, нова назва «{CategoryName}». Користувач: {Username}",
            category.Id, category.Name, _currentUser.CurrentUser.Username);
        return category;
    }

    public void Delete(int id)
    {
        if (!_currentUser.IsAdmin)
        {
            throw Refuse($"видалити категорію {id}", ManageAdminOnlyMessage);
        }

        var productCount = _repository.CountProducts(id);
        if (productCount > 0)
        {
            _logger.LogWarning("Категорію {CategoryId} не видалено: товарів у ній — {ProductCount}. Користувач: {Username}",
                id, productCount, _currentUser.CurrentUser.Username);
            throw new ValidationException(
                $"Категорію не можна видалити: у ній {productCount} {ProductsWord(productCount)}.");
        }

        var name = _repository.GetAll().FirstOrDefault(existing => existing.Id == id)?.Name;
        try
        {
            if (!_repository.Delete(id))
            {
                throw RefuseNotFound("видалити", id);
            }
        }
        catch (RecordInUseException)
        {
            _logger.LogWarning("Категорію {CategoryId} не видалено: база даних повідомила, що в ній є товари. Користувач: {Username}",
                id, _currentUser.CurrentUser.Username);
            throw new ValidationException(InUseMessage);
        }

        _logger.LogInformation("Категорію {CategoryId} «{CategoryName}» видалено. Користувач: {Username}",
            id, name, _currentUser.CurrentUser.Username);
    }

    private Category CreateValidCategory(int id, string? name)
    {
        var category = new Category { Id = id, Name = name?.Trim() ?? string.Empty };
        if (!category.Validate())
        {
            throw new ValidationException(category.Name.Length == 0 ? NameRequiredMessage : NameTooLongMessage);
        }

        if (_repository.GetAll().Any(existing => existing.Id != id && IsSameName(existing.Name, category.Name)))
        {
            throw RefuseDuplicate(category.Name);
        }

        return category;
    }

    private ValidationException Refuse(string action, string message)
    {
        _logger.LogWarning("Відмова за роллю: користувач {Username} ({Role}), спроба {Action}",
            _currentUser.CurrentUser.Username, _currentUser.Role, action);
        return new ValidationException(message);
    }

    private ValidationException RefuseDuplicate(string name)
    {
        _logger.LogWarning("Категорію «{CategoryName}» не збережено: така назва вже існує. Користувач: {Username}",
            name, _currentUser.CurrentUser.Username);
        return new ValidationException(DuplicateNameMessage);
    }

    private ValidationException RefuseNotFound(string action, int id)
    {
        _logger.LogWarning("Не вдалося {Action} категорію {CategoryId}: її вже немає в базі. Користувач: {Username}",
            action, id, _currentUser.CurrentUser.Username);
        return new ValidationException(NotFoundMessage);
    }

    private static bool IsSameName(string existing, string candidate) =>
        string.Equals(existing.Trim(), candidate, StringComparison.OrdinalIgnoreCase);

    public static IReadOnlyList<Category> Filter(IEnumerable<Category> categories, string? query)
    {
        ArgumentNullException.ThrowIfNull(categories);
        return categories.Where(category => category.MatchesSearch(query)).ToList();
    }

    private static string ProductsWord(int count) => (count % 10, count % 100) switch
    {
        (1, not 11) => "товар",
        (2 or 3 or 4, not (12 or 13 or 14)) => "товари",
        _ => "товарів"
    };
}

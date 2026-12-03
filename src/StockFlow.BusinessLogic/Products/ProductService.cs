using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess.Products;
using StockFlow.Domain;

namespace StockFlow.BusinessLogic.Products;

public sealed class ProductService
{
    public const string AdminOnlyMessage = "Додавати товари може лише Адміністратор.";
    public const string NameRequiredMessage = "Назва товару обов'язкова.";
    public const string CategoryRequiredMessage = "Оберіть категорію товару.";
    public const string UnitRequiredMessage = "Оберіть одиницю виміру.";
    public const string InvalidProductMessage = "Некоректні дані товару.";
    public const string ManageAdminOnlyMessage = "Змінювати й видаляти товари може лише Адміністратор.";
    public const string NotFoundMessage = "Товар не знайдено. Оновіть список.";
    public const string UnitLockedMessage = "Одиницю виміру не можна змінити: для товару вже є залишки або рухи.";
    public const string InUseMessage = "Товар не можна видалити: для нього є залишки або рухи товару.";
    public static readonly string NameTooLongMessage =
        $"Назва товару не може бути довшою за {Product.MaxNameLength} символів.";

    private readonly IProductRepository _repository;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<ProductService> _logger;

    public ProductService(IProductRepository repository, ICurrentUserContext currentUser, ILogger<ProductService> logger)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(currentUser);
        ArgumentNullException.ThrowIfNull(logger);
        _repository = repository;
        _currentUser = currentUser;
        _logger = logger;
    }

    public IReadOnlyList<Product> GetAll() => _repository.GetAll();

    public Product Add(string? name, int? categoryId, UnitOfMeasure? unit)
    {
        if (!_currentUser.IsAdmin)
        {
            throw Refuse("додати товар", AdminOnlyMessage);
        }

        var product = CreateValidProduct(0, name, categoryId, unit);
        product.Id = _repository.Add(product);
        _logger.LogInformation(
            "Товар {ProductId} «{ProductName}» додано (категорія {CategoryId}, одиниця {Unit}). Користувач: {Username}",
            product.Id, product.Name, product.CategoryId, product.Unit, _currentUser.CurrentUser.Username);
        return product;
    }

    public Product Update(int id, string? name, int? categoryId, UnitOfMeasure? unit)
    {
        if (!_currentUser.IsAdmin)
        {
            throw Refuse($"змінити товар {id}", ManageAdminOnlyMessage);
        }

        var product = CreateValidProduct(id, name, categoryId, unit);
        var current = _repository.GetById(id) ?? throw RefuseNotFound("змінити", id);
        if (current.Unit != product.Unit && _repository.HasRelatedRecords(id))
        {
            _logger.LogWarning(
                "Одиницю виміру товару {ProductId} не змінено з {OldUnit} на {NewUnit}: є залишки або рухи. Користувач: {Username}",
                id, current.Unit, product.Unit, _currentUser.CurrentUser.Username);
            throw new ValidationException(UnitLockedMessage);
        }

        if (!_repository.Update(product))
        {
            throw RefuseNotFound("змінити", id);
        }

        _logger.LogInformation(
            "Товар {ProductId} змінено: «{ProductName}», категорія {CategoryId}, одиниця {Unit}. Користувач: {Username}",
            product.Id, product.Name, product.CategoryId, product.Unit, _currentUser.CurrentUser.Username);
        return product;
    }

    public void Delete(int id)
    {
        if (!_currentUser.IsAdmin)
        {
            throw Refuse($"видалити товар {id}", ManageAdminOnlyMessage);
        }

        if (_repository.HasRelatedRecords(id))
        {
            throw RefuseInUse(id);
        }

        var name = _repository.GetById(id)?.Name;
        try
        {
            if (!_repository.Delete(id))
            {
                throw RefuseNotFound("видалити", id);
            }
        }
        catch (RecordInUseException)
        {
            throw RefuseInUse(id);
        }

        _logger.LogInformation("Товар {ProductId} «{ProductName}» видалено. Користувач: {Username}",
            id, name, _currentUser.CurrentUser.Username);
    }

    private ValidationException Refuse(string action, string message)
    {
        _logger.LogWarning("Відмова за роллю: користувач {Username} ({Role}), спроба {Action}",
            _currentUser.CurrentUser.Username, _currentUser.Role, action);
        return new ValidationException(message);
    }

    private ValidationException RefuseNotFound(string action, int id)
    {
        _logger.LogWarning("Не вдалося {Action} товар {ProductId}: його вже немає в базі. Користувач: {Username}",
            action, id, _currentUser.CurrentUser.Username);
        return new ValidationException(NotFoundMessage);
    }

    private ValidationException RefuseInUse(int id)
    {
        _logger.LogWarning("Товар {ProductId} не видалено: для нього є залишки або рухи. Користувач: {Username}",
            id, _currentUser.CurrentUser.Username);
        return new ValidationException(InUseMessage);
    }

    private static Product CreateValidProduct(int id, string? name, int? categoryId, UnitOfMeasure? unit)
    {
        var trimmedName = name?.Trim() ?? string.Empty;
        if (trimmedName.Length == 0)
        {
            throw new ValidationException(NameRequiredMessage);
        }

        if (trimmedName.Length > Product.MaxNameLength)
        {
            throw new ValidationException(NameTooLongMessage);
        }

        if (categoryId is not > 0)
        {
            throw new ValidationException(CategoryRequiredMessage);
        }

        if (unit is null || !Enum.IsDefined(unit.Value))
        {
            throw new ValidationException(UnitRequiredMessage);
        }

        var product = new Product { Id = id, Name = trimmedName, CategoryId = categoryId.Value, Unit = unit.Value };
        if (!product.Validate())
        {
            throw new ValidationException(InvalidProductMessage);
        }

        return product;
    }

    public static IReadOnlyList<Product> Filter(IEnumerable<Product> products, int? categoryId, string? query)
    {
        ArgumentNullException.ThrowIfNull(products);
        return products
            .Where(product => (categoryId is null || product.CategoryId == categoryId) && product.MatchesSearch(query))
            .ToList();
    }
}

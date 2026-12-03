using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess.Suppliers;
using StockFlow.DataAccess.Products;
using StockFlow.Domain;

namespace StockFlow.BusinessLogic.Suppliers;

public sealed class SupplierService
{
    public const string AdminOnlyMessage = "Виконувати цю дію може лише Адміністратор.";
    public const string NameRequiredMessage = "Назва постачальника обов'язкова.";
    public static readonly string NameTooLongMessage =
        $"Назва постачальника не може бути довшою за {Supplier.MaxNameLength} символів.";
    public static readonly string PhoneTooLongMessage =
        $"Телефон не може бути довшим за {Supplier.MaxPhoneLength} символів.";
    public const string InvalidEmailMessage = "Некоректна електронна пошта постачальника.";

    private readonly ISupplierRepository _repository;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<SupplierService> _logger;

    public SupplierService(ISupplierRepository repository, ICurrentUserContext currentUser,
        ILogger<SupplierService>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(currentUser);
        _repository = repository;
        _currentUser = currentUser;
        _logger = logger ?? NullLogger<SupplierService>.Instance;
    }

    public IReadOnlyList<Supplier> GetAll() => _repository.GetAll();

    public Supplier Add(string? name, string? phone = null, string? email = null)
    {
        EnsureAdmin("add");

        var supplier = Build(name, phone, email);
        supplier.Id = _repository.Add(supplier);
        LogChange("add", supplier.Id);
        return supplier;
    }

    private static Supplier Build(string? name, string? phone, string? email)
    {
        var supplier = new Supplier
        {
            Name = name?.Trim() ?? string.Empty,
            Phone = NormalizeOptional(phone),
            Email = NormalizeOptional(email)
        };

        if (!supplier.Validate())
        {
            if (supplier.Name.Length == 0)
            {
                throw new ValidationException(NameRequiredMessage);
            }
            if (supplier.Name.Length > Supplier.MaxNameLength)
            {
                throw new ValidationException(NameTooLongMessage);
            }
            if (supplier.Phone?.Length > Supplier.MaxPhoneLength)
            {
                throw new ValidationException(PhoneTooLongMessage);
            }
            throw new ValidationException(InvalidEmailMessage);
        }

        return supplier;
    }

    public Supplier Update(int id, string? name, string? phone = null, string? email = null)
    {
        EnsureAdmin("edit", id);
        var supplier = Build(name, phone, email);
        supplier.Id = id;
        if (!_repository.Update(supplier)) throw new ValidationException("Постачальника вже видалено. Оновіть список.");
        LogChange("edit", id);
        return supplier;
    }

    public void Delete(int id)
    {
        EnsureAdmin("delete", id);
        try
        {
            if (!_repository.Delete(id)) throw new ValidationException("Постачальника вже видалено. Оновіть список.");
        }
        catch (RecordInUseException)
        {
            _logger.LogWarning("Supplier {SupplierId} delete denied for administrator {ActorId}: movement history exists",
                id, _currentUser.UserId);
            throw new ValidationException("Неможливо видалити постачальника з рухами товарів.");
        }
        LogChange("delete", id);
    }

    private void EnsureAdmin(string operation, int? supplierId = null)
    {
        if (_currentUser.IsAuthenticated && _currentUser.IsAdmin)
            return;
        _logger.LogWarning("Supplier {Operation} denied for actor {ActorId}, supplier {SupplierId}: admin role required",
            operation, _currentUser.IsAuthenticated ? _currentUser.UserId : null, supplierId);
        throw new ValidationException(AdminOnlyMessage);
    }

    private void LogChange(string operation, int id) =>
        _logger.LogInformation("Supplier {Operation} completed by administrator {ActorId}, supplier {SupplierId}",
            operation, _currentUser.UserId, id);

    public static IReadOnlyList<Supplier> Filter(IEnumerable<Supplier> suppliers, string? query)
    {
        ArgumentNullException.ThrowIfNull(suppliers);
        return suppliers.Where(supplier => supplier.MatchesSearch(query)).ToList();
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

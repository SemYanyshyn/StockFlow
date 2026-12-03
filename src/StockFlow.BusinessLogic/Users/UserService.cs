using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic.Products;
using StockFlow.DataAccess.Products;
using StockFlow.DataAccess.Users;
using StockFlow.Domain;

namespace StockFlow.BusinessLogic.Users;

public sealed class UserService
{
    public const string AdminOnlyMessage = "Виконувати цю дію може лише Адміністратор.";
    public const string LastAdminMessage = "Не можна позбавити систему останнього активного Адміністратора.";
    public const string SelfBlockMessage = "Не можна заблокувати власний обліковий запис.";
    public const string SelfDeleteMessage = "Не можна видалити власний обліковий запис.";
    public const string InUseMessage = "Користувач має зареєстровані рухи товарів. Замість видалення заблокуйте обліковий запис.";
    public const string DuplicateMessage = "Користувач із таким логіном уже існує.";
    public static readonly string PasswordTooShortMessage = $"Пароль має містити щонайменше {User.MinPasswordLength} символів.";
    public const string NotFoundMessage = "Користувача вже видалено. Оновіть список.";
    private readonly IUserRepository _repository;
    private readonly ICurrentUserContext _current;
    private readonly IPasswordHasher _hasher;
    private readonly ILogger<UserService> _logger;

    public UserService(IUserRepository repository, ICurrentUserContext current, IPasswordHasher hasher,
        ILogger<UserService>? logger = null)
    {
        _repository = repository;
        _current = current;
        _hasher = hasher;
        _logger = logger ?? NullLogger<UserService>.Instance;
    }

    private void EnsureAdmin(string operation, int? targetId = null)
    {
        if (!_current.IsAuthenticated || !_current.IsAdmin)
            throw Denied(operation, targetId, "admin role required", AdminOnlyMessage);
    }
    private IUserManagementTransaction Begin(string operation, int? targetId = null)
    {
        EnsureAdmin(operation, targetId);
        var transaction = _repository.BeginManagement();
        // A second app may have blocked/demoted this actor since login.
        try
        {
            var actor = transaction.GetById(_current.UserId);
            if (actor is not { IsActive: true, Role: UserRole.Admin })
                throw Denied(operation, targetId, "active admin role required", AdminOnlyMessage);
            return transaction;
        }
        catch { transaction.Dispose(); throw; }
    }
    public IReadOnlyList<User> GetAll()
    {
        using var transaction = Begin("list");
        // The lock also keeps the actor check valid until this protected read completes.
        var users = transaction.GetAll();
        transaction.Commit();
        return users.Select(PublicUser).ToArray();
    }
    public IReadOnlyList<User> Filter(IEnumerable<User> users, string? query, UserRole? role)
    {
        EnsureAdmin("filter");
        if (role.HasValue && !Enum.IsDefined(role.Value)) throw new ValidationException("Некоректна роль користувача.");
        return users.Where(u => u.MatchesSearch(query) && (!role.HasValue || u.Role == role)).ToArray();
    }
    public User Create(string? username, string? fullName, string? password, UserRole role)
    {
        EnsureAdmin("create");
        var user = new User { Username = username?.Trim() ?? "", FullName = fullName?.Trim() ?? "", Role = role };
        ValidateIdentity(user);
        if (string.IsNullOrWhiteSpace(password)) throw new ValidationException("Пароль обов’язковий.");
        if (password.Length < User.MinPasswordLength) throw new ValidationException(PasswordTooShortMessage);
        if (password.Length > User.MaxPasswordLength) throw new ValidationException($"Пароль не може перевищувати {User.MaxPasswordLength} символів.");
        user.PasswordHash = _hasher.Hash(password);
        using var transaction = Begin("create");
        try { user.Id = transaction.Add(user); }
        catch (DuplicateUsernameException)
        {
            throw Denied("create", null, "duplicate login", DuplicateMessage);
        }
        transaction.Commit();
        Committed("create", user.Id);
        return PublicUser(user);
    }
    public User Update(int id, string? fullName, UserRole role)
    {
        using var transaction = Begin("edit", id);
        var user = Find(transaction, id);
        var oldRole = user.Role;
        user.FullName = fullName?.Trim() ?? "";
        user.Role = role;
        ValidateIdentity(user);
        if (oldRole == UserRole.Admin && user.IsActive && role != UserRole.Admin)
            ProtectLastAdmin(transaction, "edit", id);
        if (!transaction.Update(user)) throw new ValidationException(NotFoundMessage);
        transaction.Commit();
        Committed("edit", id);
        if (id == _current.UserId && _current is AuthenticatedUserContext context) context.SignIn(user);
        return PublicUser(user);
    }
    public void SetActive(int id, bool active)
    {
        var operation = active ? "unblock" : "block";
        using var transaction = Begin(operation, id);
        var user = Find(transaction, id);
        if (!active && id == _current.UserId) throw Denied(operation, id, "self-block", SelfBlockMessage);
        if (!active && user.IsActive && user.Role == UserRole.Admin) ProtectLastAdmin(transaction, operation, id);
        if (!transaction.SetActive(id, active)) throw new ValidationException(NotFoundMessage);
        transaction.Commit();
        Committed(operation, id);
    }
    public void Delete(int id)
    {
        using var transaction = Begin("delete", id);
        var user = Find(transaction, id);
        if (id == _current.UserId) throw Denied("delete", id, "self-delete", SelfDeleteMessage);
        if (user.IsActive && user.Role == UserRole.Admin) ProtectLastAdmin(transaction, "delete", id);
        if (transaction.HasMovements(id)) throw new ValidationException(InUseMessage);
        try
        {
            if (!transaction.Delete(id)) throw new ValidationException(NotFoundMessage);
        }
        catch (RecordInUseException) { throw new ValidationException(InUseMessage); }
        transaction.Commit();
        Committed("delete", id);
    }
    private static User Find(IUserManagementTransaction transaction, int id) =>
        transaction.GetById(id) ?? throw new ValidationException(NotFoundMessage);
    private void ProtectLastAdmin(IUserManagementTransaction transaction, string operation, int targetId)
    {
        if (transaction.CountActiveAdmins() <= 1)
            throw Denied(operation, targetId, "last active admin", LastAdminMessage);
    }

    private ValidationException Denied(string operation, int? targetId, string reason, string message)
    {
        _logger.LogWarning("User {Operation} denied for actor {ActorId}, target {TargetId}: {Reason}",
            operation, _current.IsAuthenticated ? _current.UserId : null, targetId, reason);
        return new ValidationException(message);
    }

    private void Committed(string operation, int targetId) =>
        _logger.LogInformation("User {Operation} committed by administrator {ActorId}, target {TargetId}",
            operation, _current.UserId, targetId);
    private static void ValidateIdentity(User user)
    {
        if (string.IsNullOrWhiteSpace(user.Username)) throw new ValidationException("Логін обов’язковий.");
        if (user.Username.Length > User.MaxUsernameLength) throw new ValidationException($"Логін не може перевищувати {User.MaxUsernameLength} символів.");
        if (string.IsNullOrWhiteSpace(user.FullName)) throw new ValidationException("ПІБ обов’язкове.");
        if (user.FullName.Length > User.MaxFullNameLength) throw new ValidationException($"ПІБ не може перевищувати {User.MaxFullNameLength} символів.");
        if (!Enum.IsDefined(user.Role)) throw new ValidationException("Некоректна роль користувача.");
    }
    private static User PublicUser(User user) => new()
    {
        Id = user.Id,
        Username = user.Username,
        FullName = user.FullName,
        Role = user.Role,
        IsActive = user.IsActive
    };
}

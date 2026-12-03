using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic.Products;
using StockFlow.DataAccess.Users;
using StockFlow.Domain;

namespace StockFlow.BusinessLogic.Users;

public sealed class AuthService
{
    public const string InvalidCredentialsMessage = "Невірний логін або пароль";
    public const string BlockedMessage = "Обліковий запис заблоковано. Зверніться до Адміністратора.";
    private readonly Func<IUserRepository> _repository;
    private readonly IPasswordHasher _hasher;
    private readonly AuthenticatedUserContext _context;
    private readonly ILogger<AuthService> _logger;

    public AuthService(Func<IUserRepository> repository, IPasswordHasher hasher,
        AuthenticatedUserContext context, ILogger<AuthService>? logger = null)
    {
        _repository = repository;
        _hasher = hasher;
        _context = context;
        _logger = logger ?? NullLogger<AuthService>.Instance;
    }

    public void Login(string? username, string? password)
    {
        _context.Clear();
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password) ||
            username.Trim().Length > User.MaxUsernameLength || password.Length > User.MaxPasswordLength)
            throw InvalidCredentials();
        User? user;
        try
        {
            user = _repository().GetByUsername(username.Trim());
        }
        catch (Exception error)
        {
            _logger.LogError("Login database lookup failed ({ErrorType})", error.GetType().Name);
            throw;
        }
        if (user is null || !_hasher.Verify(password, user.PasswordHash))
            throw InvalidCredentials();
        if (!user.IsActive)
        {
            _logger.LogWarning("Login denied for blocked user {UserId}", user.Id);
            throw new ValidationException(BlockedMessage);
        }
        if (!Enum.IsDefined(user.Role)) throw InvalidCredentials();
        _context.SignIn(user);
        _logger.LogInformation("Login succeeded for user {UserId}", user.Id);
    }

    private ValidationException InvalidCredentials()
    {
        _logger.LogWarning("Login denied: invalid credentials");
        return new ValidationException(InvalidCredentialsMessage);
    }
}

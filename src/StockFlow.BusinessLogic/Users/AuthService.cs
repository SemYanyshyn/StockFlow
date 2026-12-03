using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using StockFlow.BusinessLogic.Products;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Users;
using StockFlow.Domain;

namespace StockFlow.BusinessLogic.Users;

public sealed class AuthService
{
    public const string InvalidCredentialsMessage = "Невірний логін або пароль";
    public const string BlockedMessage = "Обліковий запис заблоковано. Зверніться до Адміністратора.";
    public const string RetryLaterMessage = "Забагато невдалих спроб входу. Спробуйте знову через кілька хвилин.";
    private readonly Func<IUserRepository> _repository;
    private readonly IPasswordHasher _hasher;
    private readonly AuthenticatedUserContext _context;
    private readonly ILogger<AuthService> _logger;
    private readonly LoginAttemptLimiter _attempts;
    private readonly object _loginLock = new();

    public AuthService(Func<IUserRepository> repository, IPasswordHasher hasher,
        AuthenticatedUserContext context, ILogger<AuthService>? logger = null, TimeProvider? clock = null)
    {
        _repository = repository;
        _hasher = hasher;
        _context = context;
        _logger = logger ?? NullLogger<AuthService>.Instance;
        _attempts = new LoginAttemptLimiter(clock ?? TimeProvider.System);
    }

    public void Login(string? username, string? password)
    {
        lock (_loginLock)
        {
            _context.Clear();
            var login = username?.Trim();
            if (string.IsNullOrEmpty(login) || login.Length > User.MaxUsernameLength)
                throw InvalidCredentials(login);

            if (_attempts.IsBlocked(login))
                throw new ValidationException(RetryLaterMessage);

            if (string.IsNullOrWhiteSpace(password) || password.Length > User.MaxPasswordLength)
                throw InvalidCredentials(login);

            Authenticate(login, password);
        }
    }

    private void Authenticate(string login, string password)
    {
        User? user;
        try
        {
            user = _repository().GetByUsername(login);
        }
        catch (Exception error) when (error is not DatabaseOpenException)
        {
            _logger.LogError("Login database lookup failed ({ErrorType})", error.GetType().Name);
            throw;
        }
        if (user is null || !_hasher.Verify(password, user.PasswordHash))
            throw InvalidCredentials(login);
        if (!user.IsActive)
        {
            _logger.LogWarning("Login denied for blocked user {UserId}", user.Id);
            RecordFailure(login);
            throw new ValidationException(BlockedMessage);
        }
        if (!Enum.IsDefined(user.Role)) throw InvalidCredentials(login);
        _context.SignIn(user);
        _attempts.Reset(login);
        _logger.LogInformation("Login succeeded for user {UserId} (login {Login}, role {Role})",
            user.Id, LoginForLog(user.Username), user.Role);
    }

    private ValidationException InvalidCredentials(string? login)
    {
        _logger.LogWarning("Login denied: invalid credentials for login {Login}", LoginForLog(login));
        if (!string.IsNullOrEmpty(login) && login.Length <= User.MaxUsernameLength)
            RecordFailure(login);
        return new ValidationException(InvalidCredentialsMessage);
    }

    private static string LoginForLog(string? login)
    {
        if (string.IsNullOrEmpty(login)) return "<missing>";
        if (login.Length > User.MaxUsernameLength) return "<too long>";
        return string.Concat(login.Select(character =>
            char.IsControl(character) || character is '\u2028' or '\u2029' ? '\uFFFD' : character));
    }

    private void RecordFailure(string login)
    {
        if (_attempts.RecordFailure(login))
            _logger.LogWarning("Login rate limit applied after repeated failures");
    }
}

using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess.Users;
using StockFlow.Domain;
using Xunit;

namespace StockFlow.Tests;

public sealed class AuthServiceTests
{
    private const string LegacyPassword = "1234567";

    private sealed class TestClock : TimeProvider
    {
        private long _timestamp;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => _timestamp;
        public void Advance(TimeSpan interval) => _timestamp += interval.Ticks;
    }

    private sealed class TestHasher : IPasswordHasher
    {
        public string Hash(string password) => throw new NotSupportedException();
        public bool Verify(string password, string encodedHash) => password == LegacyPassword;
    }

    private static (AuthService Auth, TestClock Clock, FakeLogger<AuthService> Logger, AuthenticatedUserContext Context, Repository Repository)
        CreateThrottleFixture()
    {
        var repository = new Repository { User = new User { Id = 42, Username = "demo" } };
        var context = new AuthenticatedUserContext();
        var clock = new TestClock();
        var logger = new FakeLogger<AuthService>();
        return (new AuthService(() => repository, new TestHasher(), context, logger, clock), clock, logger, context, repository);
    }

    [Fact]
    public void FiveFailuresBlockSixthAttemptUntilFiveMinutesHaveElapsed()
    {
        var (auth, clock, logger, context, repository) = CreateThrottleFixture();
        for (var attempt = 0; attempt < 5; attempt++)
            Assert.Equal(AuthService.InvalidCredentialsMessage,
                Assert.Throws<ValidationException>(() => auth.Login("demo", "wrong")).Message);

        Assert.Equal(AuthService.RetryLaterMessage,
            Assert.Throws<ValidationException>(() => auth.Login(" demo ", LegacyPassword)).Message);
        Assert.False(context.IsAuthenticated);
        Assert.Equal(5, repository.LookupCount);
        Assert.Single(logger.At(LogLevel.Warning), entry => entry.Message == "Login rate limit applied after repeated failures");

        clock.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromTicks(1));
        Assert.Equal(AuthService.RetryLaterMessage, Assert.Throws<ValidationException>(() => auth.Login("demo", LegacyPassword)).Message);
        Assert.Equal(5, repository.LookupCount);
        clock.Advance(TimeSpan.FromTicks(1));
        auth.Login("demo", LegacyPassword);
        Assert.True(context.IsAuthenticated);
    }

    [Fact]
    public void SuccessfulLoginResetsPreviousFailures()
    {
        var (auth, _, _, context, _) = CreateThrottleFixture();
        for (var group = 0; group < 2; group++)
        {
            for (var attempt = 0; attempt < 4; attempt++)
                Assert.Throws<ValidationException>(() => auth.Login("demo", "wrong"));
            auth.Login("demo", LegacyPassword);
            Assert.True(context.IsAuthenticated);
        }
    }

    [Fact]
    public void CountsOnlyRecentFailuresForTheSameCaseSensitiveLogin()
    {
        var (auth, clock, logger, context, _) = CreateThrottleFixture();
        Assert.Throws<ValidationException>(() => auth.Login("demo", "wrong"));
        clock.Advance(TimeSpan.FromMinutes(4));
        for (var attempt = 0; attempt < 3; attempt++)
        {
            Assert.Throws<ValidationException>(() => auth.Login("demo", "wrong"));
            Assert.Throws<ValidationException>(() => auth.Login("DEMO", "wrong"));
        }
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.Throws<ValidationException>(() => auth.Login("demo", "wrong"));
        auth.Login("demo", LegacyPassword);
        Assert.True(context.IsAuthenticated);
        Assert.DoesNotContain(logger.Entries, entry => entry.Message.Contains("rate limit"));
    }

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Employee)]
    public void LoginLogsOutcomesWithoutCredentialsOrProviderException(UserRole role)
    {
        const string password = "Audit-Only-Password";
        var hasher = new Pbkdf2PasswordHasher();
        var hash = hasher.Hash(password);
        var user = new User { Id = 42, Username = "demo", PasswordHash = hash, Role = role };
        var repository = new Repository { User = user };
        var logger = new FakeLogger<AuthService>();
        var databaseFailed = false;
        var auth = new AuthService(
            () => databaseFailed ? throw new InvalidOperationException(hash) : repository,
            hasher, new AuthenticatedUserContext(), logger);

        auth.Login(" demo ", password);
        Assert.Throws<ValidationException>(() => auth.Login(" demo ", "Wrong-Password"));
        Assert.Throws<ValidationException>(() => auth.Login(" unknown ", "Wrong-Password"));
        user.IsActive = false;
        Assert.Throws<ValidationException>(() => auth.Login("demo", password));
        databaseFailed = true;
        Assert.Throws<InvalidOperationException>(() => auth.Login("demo", password));

        Assert.Collection(logger.Entries,
            entry => Assert.Equal((LogLevel.Information, $"Login succeeded for user 42 (login demo, role {role})"), (entry.Level, entry.Message)),
            entry => Assert.Equal((LogLevel.Warning, "Login denied: invalid credentials for login demo"), (entry.Level, entry.Message)),
            entry => Assert.Equal((LogLevel.Warning, "Login denied: invalid credentials for login unknown"), (entry.Level, entry.Message)),
            entry => Assert.Equal((LogLevel.Warning, "Login denied for blocked user 42"), (entry.Level, entry.Message)),
            entry => Assert.Equal((LogLevel.Error, "Login database lookup failed (InvalidOperationException)"), (entry.Level, entry.Message)));
        Assert.All(logger.Entries, entry =>
        {
            Assert.DoesNotContain(password, entry.Message);
            Assert.DoesNotContain("Wrong-Password", entry.Message);
            Assert.DoesNotContain(hash, entry.Message);
            Assert.Null(entry.Exception);
        });
    }

    [Fact]
    public void InvalidLoginWarningKeepsUserInputOnOneLine()
    {
        var logger = new FakeLogger<AuthService>();
        var auth = new AuthService(() => new Repository(), new Pbkdf2PasswordHasher(), new AuthenticatedUserContext(), logger);

        Assert.Throws<ValidationException>(() => auth.Login("demo\r\nforged", "Wrong-Password"));

        var entry = Assert.Single(logger.At(LogLevel.Warning));
        Assert.Equal("Login denied: invalid credentials for login demo\uFFFD\uFFFDforged", entry.Message);
        Assert.DoesNotContain("Wrong-Password", entry.Message);
        Assert.Null(entry.Exception);
    }

    private sealed class Repository : IUserRepository
    {
        public IReadOnlyList<User> GetAll() => User is null ? Array.Empty<User>() : new[] { User };
        public IUserManagementTransaction BeginManagement() => throw new NotSupportedException();
        public User? User { get; set; }
        public int LookupCount { get; private set; }
        public User? GetByUsername(string username)
        {
            LookupCount++;
            return User?.Username == username ? User : null;
        }
    }

    [Theory]
    [InlineData(null, "Password!")]
    [InlineData("", "Password!")]
    [InlineData(" \t", "Password!")]
    [InlineData("demo", null)]
    [InlineData("demo", "")]
    [InlineData("demo", " \t")]
    public void BlankCredentialsAreRejectedBeforeCreatingRepository(string? username, string? password)
    {
        var context = new AuthenticatedUserContext();
        var logger = new FakeLogger<AuthService>();
        var auth = new AuthService(
            () => throw new InvalidOperationException("The repository factory must not be called."),
            new Pbkdf2PasswordHasher(),
            context, logger);

        var error = Assert.Throws<ValidationException>(() => auth.Login(username, password));

        Assert.Equal(AuthService.InvalidCredentialsMessage, error.Message);
        Assert.False(context.IsAuthenticated);
        var login = string.IsNullOrWhiteSpace(username) ? "<missing>" : username.Trim();
        Assert.Equal($"Login denied: invalid credentials for login {login}", Assert.Single(logger.At(LogLevel.Warning)).Message);
    }

    [Fact]
    public void HashUsesRandomSaltAndVerifiesExactPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var first = hasher.Hash(" secret ");
        var second = hasher.Hash(" secret ");
        Assert.NotEqual(first, second);
        Assert.StartsWith("pbkdf2-sha256$v1$600000$", first);
        Assert.True(first.Length <= 255);
        Assert.True(hasher.Verify(" secret ", first));
        Assert.False(hasher.Verify("secret", first));
        Assert.False(hasher.Verify("wrong", first));
    }

    [Theory]
    [InlineData("")]
    [InlineData("placeholder-not-a-hash")]
    [InlineData("pbkdf2-sha256$v2$600000$a$b")]
    [InlineData("pbkdf2-sha256$v1$9999999999999$a$b")]
    [InlineData("pbkdf2-sha256$v1$2000001$a$b")]
    [InlineData("pbkdf2-sha256$v1$0$a$b")]
    [InlineData("pbkdf2-sha256$v1$600000$bad-base64$bad-base64")]
    [InlineData("pbkdf2-sha256$v1$600000$YQ==$Yg==")]
    public void MalformedHashesAreControlledFailures(string hash) =>
        Assert.False(new Pbkdf2PasswordHasher().Verify("password", hash));

    [Theory]
    [InlineData(UserRole.Admin)]
    [InlineData(UserRole.Employee)]
    public void LoginSetsMatchingContextWithoutExposingCredentials(UserRole role)
    {
        var hasher = new Pbkdf2PasswordHasher();
        var repository = new Repository { User = new User { Id = 42, Username = "demo", FullName = "Ім’я", Role = role, PasswordHash = hasher.Hash("Password!") } };
        var context = new AuthenticatedUserContext();
        var auth = new AuthService(() => repository, hasher, context);
        auth.Login(" demo ", "Password!");
        ICurrentUserContext current = context;
        Assert.Equal(42, current.UserId);
        Assert.Equal(role, current.Role);
        Assert.Equal(role == UserRole.Admin, current.IsAdmin);
        Assert.Empty(current.CurrentUser.PasswordHash);
        current.CurrentUser.Role = (UserRole)99;
        repository.User.Role = (UserRole)99;
        Assert.Equal(role, current.Role);
        Assert.Equal(AuthService.InvalidCredentialsMessage,
            Assert.Throws<ValidationException>(() => auth.Login("missing", "Password!")).Message);
        Assert.False(context.IsAuthenticated);
    }

    [Fact]
    public void UnknownWrongAndCorruptCredentialsHaveSameMessageAndBlockedStatusNeedsCorrectPassword()
    {
        var hasher = new Pbkdf2PasswordHasher();
        var user = new User { Username = "demo", PasswordHash = hasher.Hash("Password!"), IsActive = false };
        var repository = new Repository { User = user };
        var context = new AuthenticatedUserContext();
        var auth = new AuthService(() => repository, hasher, context);
        Assert.Equal(AuthService.InvalidCredentialsMessage, Assert.Throws<ValidationException>(() => auth.Login("missing", "Password!")).Message);
        Assert.Equal(AuthService.InvalidCredentialsMessage, Assert.Throws<ValidationException>(() => auth.Login("demo", "wrong")).Message);
        Assert.Equal(AuthService.BlockedMessage, Assert.Throws<ValidationException>(() => auth.Login("demo", "Password!")).Message);
        Assert.False(context.IsAuthenticated);
        user.IsActive = true;
        auth.Login("demo", "Password!");
        Assert.True(context.IsAuthenticated);
        user.PasswordHash = "corrupt";
        Assert.Equal(AuthService.InvalidCredentialsMessage, Assert.Throws<ValidationException>(() => auth.Login("demo", "Password!")).Message);
    }

    [Fact]
    public void RepositoryFailuresDoNotAuthenticate()
    {
        var context = new AuthenticatedUserContext();
        var auth = new AuthService(() => throw new InvalidOperationException("DB unavailable"), new Pbkdf2PasswordHasher(), context);
        Assert.Throws<InvalidOperationException>(() => auth.Login("demo", "Password!"));
        Assert.False(context.IsAuthenticated);
    }
}

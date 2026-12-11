using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Products;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Users;
using StockFlow.Domain;
using StockFlow.UI.Services;
using StockFlow.UI.ViewModels;
using Xunit;

namespace StockFlow.Tests;

public sealed class UsersErrorLoggingTests
{
    private const string SensitiveDetail = "Password=internal-provider-detail";
    private const string ValidPassword = "test-only-password";
    private const string NewUsername = "new-user";
    private const string ReloadErrorMessage = "Зміни збережено, але оновити список не вдалося. Натисніть «Оновити».";

    [Fact]
    public async Task LoadLogsUnexpectedFailureAndShowsConnectionMessage()
    {
        var logger = new FakeLogger<UsersViewModel>();
        var screen = CreateScreen(new Repository(() => throw new InvalidOperationException(SensitiveDetail)), logger);

        await screen.LoadAsync();

        AssertSafeError(logger, "завантаження користувачів");
        Assert.Equal(DataErrorText.ConnectionFailed, screen.ErrorMessage);
        Assert.Empty(screen.Users);
        Assert.False(screen.IsBusy);
    }

    [Fact]
    public async Task SaveLogsUnexpectedFailureAndKeepsEditorOpen()
    {
        var logger = new FakeLogger<UsersViewModel>();
        var screen = CreateScreen(new Repository(() => throw new InvalidOperationException(SensitiveDetail)), logger);
        OpenCreateEditor(screen);

        await screen.SaveCommand.ExecuteAsync(ValidPassword);

        AssertSafeError(logger, "створення користувача");
        Assert.Equal(DataErrorText.ConnectionFailed, screen.ErrorMessage);
        Assert.True(screen.IsEditorOpen);
        Assert.Equal(NewUsername, screen.EditorUsername);
        Assert.False(screen.IsBusy);
    }

    [Fact]
    public async Task ReloadFailureAfterSaveLogsSeparatelyAndKeepsSavedUserInList()
    {
        var logger = new FakeLogger<UsersViewModel>();
        var transaction = new CreateTransaction();
        var repository = new Repository(() => transaction.Committed ? throw new InvalidOperationException(SensitiveDetail) : transaction);
        var screen = CreateScreen(repository, logger);
        OpenCreateEditor(screen);

        await screen.SaveCommand.ExecuteAsync(ValidPassword);

        AssertSafeError(logger, "оновлення списку користувачів після збереження змін");
        Assert.Equal(ReloadErrorMessage, screen.ErrorMessage);
        Assert.True(transaction.Committed);
        Assert.Equal(NewUsername, Assert.Single(screen.Users).Username);
        Assert.False(screen.IsEditorOpen);
        Assert.False(screen.IsBusy);
    }

    [Fact]
    public async Task LoadShowsValidationMessageWithoutLogging()
    {
        var logger = new FakeLogger<UsersViewModel>();
        var screen = CreateScreen(new Repository(() => throw new ValidationException(UserService.AdminOnlyMessage)), logger);

        await screen.LoadAsync();

        Assert.Equal(UserService.AdminOnlyMessage, screen.ErrorMessage);
        Assert.Empty(screen.Users);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task SaveShowsValidationMessageAndKeepsEditorOpenWithoutLogging()
    {
        var logger = new FakeLogger<UsersViewModel>();
        var screen = CreateScreen(new Repository(() => throw new NotSupportedException()), logger);
        OpenCreateEditor(screen);

        await screen.SaveCommand.ExecuteAsync("short");

        Assert.Equal(UserService.PasswordTooShortMessage, screen.ErrorMessage);
        Assert.True(screen.IsEditorOpen);
        Assert.Equal(NewUsername, screen.EditorUsername);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task ReloadAfterSaveShowsValidationMessageAndClearsListWithoutLogging()
    {
        var logger = new FakeLogger<UsersViewModel>();
        var transaction = new CreateTransaction();
        var repository = new Repository(() => transaction.Committed ? throw new ValidationException(UserService.AdminOnlyMessage) : transaction);
        var screen = CreateScreen(repository, logger);
        OpenCreateEditor(screen);

        await screen.SaveCommand.ExecuteAsync(ValidPassword);

        Assert.Equal(UserService.AdminOnlyMessage, screen.ErrorMessage);
        Assert.True(transaction.Committed);
        Assert.Empty(screen.Users);
        Assert.False(screen.IsEditorOpen);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task DatabaseOpenFailureIsLoggedOncePerAttempt()
    {
        // Keep the loopback port reserved without accepting connections.
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)socket.LocalEndPoint!).Port;
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:StockFlow"] = $"Host=127.0.0.1;Port={port};Database=audit_test;Username=test;Password={ValidPassword};Timeout=1;Pooling=false"
        }).Build();
        var databaseLog = new FakeLogger<DbConnectionFactory>();
        var repository = new UserRepository(new DbConnectionFactory(configuration, databaseLog));
        var screenLog = new FakeLogger<UsersViewModel>();
        var screen = CreateScreen(repository, screenLog);

        await screen.LoadAsync();
        Assert.Equal(DataErrorText.ConnectionFailed, screen.ErrorMessage);
        Assert.Single(databaseLog.Entries);

        OpenCreateEditor(screen);
        await screen.SaveCommand.ExecuteAsync(ValidPassword);
        Assert.Equal(DataErrorText.ConnectionFailed, screen.ErrorMessage);
        Assert.Equal(2, databaseLog.Entries.Count);

        var transaction = new CreateTransaction();
        var reloadScreen = CreateScreen(new Repository(() => transaction.Committed ? repository.BeginManagement() : transaction), screenLog);
        OpenCreateEditor(reloadScreen);
        await reloadScreen.SaveCommand.ExecuteAsync(ValidPassword);
        Assert.Equal(ReloadErrorMessage, reloadScreen.ErrorMessage);
        Assert.True(transaction.Committed);
        Assert.Equal(3, databaseLog.Entries.Count);

        Assert.Empty(screenLog.Entries);
        Assert.All(databaseLog.Entries, entry =>
        {
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.DoesNotContain(ValidPassword, entry.Message);
            Assert.Null(entry.Exception);
        });
    }

    private static void AssertSafeError(FakeLogger<UsersViewModel> logger, string operation)
    {
        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains($"Збій операції {operation} (InvalidOperationException", entry.Message);
        Assert.Contains($"{nameof(Repository)}.{nameof(Repository.BeginManagement)}", entry.Message);
        Assert.DoesNotContain(SensitiveDetail, entry.Message);
        Assert.Null(entry.Exception);
    }

    private static UsersViewModel CreateScreen(IUserRepository repository, FakeLogger<UsersViewModel> logger)
    {
        var current = new TemporaryUserContext(UserRole.Admin);
        return new UsersViewModel(new UserService(repository, current, new Pbkdf2PasswordHasher()), current, new Confirmation(), logger);
    }

    private static void OpenCreateEditor(UsersViewModel screen)
    {
        screen.CreateCommand.Execute(null);
        screen.EditorUsername = NewUsername;
        screen.EditorFullName = "Новий користувач";
    }

    private sealed class Confirmation : IConfirmationService
    {
        public bool Confirm(string message) => true;
    }

    private sealed class Repository(Func<IUserManagementTransaction> beginManagement) : IUserRepository
    {
        public User? GetByUsername(string username) => throw new NotSupportedException();
        public IReadOnlyList<User> GetAll() => throw new NotSupportedException();
        public IUserManagementTransaction BeginManagement() => beginManagement();
    }

    private sealed class CreateTransaction : IUserManagementTransaction
    {
        public bool Committed { get; private set; }
        public User? GetById(int id) => id == 1 ? new User { Id = id, Role = UserRole.Admin } : null;
        public IReadOnlyList<User> GetAll() => throw new NotSupportedException();
        public int CountActiveAdmins() => throw new NotSupportedException();
        public bool HasMovements(int id) => throw new NotSupportedException();
        public int Add(User user) => 2;
        public bool Update(User user) => throw new NotSupportedException();
        public bool SetActive(int id, bool isActive) => throw new NotSupportedException();
        public bool Delete(int id) => throw new NotSupportedException();
        public void Commit() => Committed = true;
        public void Dispose() { }
    }
}

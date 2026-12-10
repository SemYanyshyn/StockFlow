using System.Data;
using System.Net;
using System.Net.Sockets;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StockFlow.BusinessLogic.Suppliers;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess;
using StockFlow.DataAccess.Suppliers;
using StockFlow.DataAccess.Users;
using StockFlow.Domain;
using StockFlow.UI.Services;
using StockFlow.UI.ViewModels;
using Xunit;

namespace StockFlow.Tests;

public sealed class SupplierErrorLoggingTests
{
    [Fact]
    public async Task OpenFailureIsLoggedOncePerOperationWithoutCredentials()
    {
        // Reserve a loopback port without listening so no real database is contacted.
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        socket.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)socket.LocalEndPoint!).Port;
        const string password = "test-only-connection-password";
        var connectionString = $"Host=127.0.0.1;Port={port};Database=audit_test;Username=test;Password={password};Timeout=1;Pooling=false";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:StockFlow"] = connectionString
        }).Build();
        var databaseLog = new FakeLogger<DbConnectionFactory>();
        var factory = new DbConnectionFactory(configuration, databaseLog);
        using var closed = factory.CreateConnection();
        Assert.Equal(ConnectionState.Closed, closed.State);
        Assert.Empty(databaseLog.Entries);

        var authLog = new FakeLogger<AuthService>();
        var context = new AuthenticatedUserContext();
        var auth = new AuthService(() => new UserRepository(factory), new Pbkdf2PasswordHasher(), context, authLog);
        var error = Assert.Throws<DatabaseOpenException>(() => auth.Login("test-user", "test-user-password"));
        Assert.Null(error.InnerException);
        Assert.DoesNotContain(password, error.ToString());
        Assert.DoesNotContain(connectionString, error.ToString());
        Assert.False(context.IsAuthenticated);
        Assert.Empty(authLog.Entries);
        Assert.Single(databaseLog.At(LogLevel.Error));

        var screenLog = new FakeLogger<SuppliersViewModel>();
        var screen = CreateScreen(new SupplierRepository(factory), screenLog);
        await screen.LoadAsync();

        Assert.Equal(ViewModelBase.DatabaseUnavailableMessage, screen.ErrorMessage);
        Assert.False(screen.IsBusy);
        Assert.Empty(screenLog.Entries);
        Assert.Equal(2, databaseLog.Entries.Count);
        Assert.All(databaseLog.Entries, entry =>
        {
            Assert.Equal(LogLevel.Error, entry.Level);
            Assert.Contains($"host 127.0.0.1, port {port}, database audit_test", entry.Message);
            Assert.DoesNotContain(password, entry.Message);
            Assert.DoesNotContain(connectionString, entry.Message);
            Assert.Null(entry.Exception);
        });
    }

    [Fact]
    public async Task SupplierScreenLogsUnexpectedExceptionWithoutItsMessage()
    {
        const string sensitiveDetail = "Password=internal-provider-detail";
        var logger = new FakeLogger<SuppliersViewModel>();
        var screen = CreateScreen(new FailingRepository(sensitiveDetail), logger);

        await screen.LoadAsync();

        var entry = Assert.Single(logger.At(LogLevel.Error));
        Assert.Contains("Збій операції load (InvalidOperationException", entry.Message);
        Assert.Contains("Стек:", entry.Message);
        Assert.DoesNotContain(sensitiveDetail, entry.Message);
        Assert.Null(entry.Exception);
        Assert.Equal("Не вдалося завантажити постачальників. Перевірте з'єднання з базою даних.", screen.ErrorMessage);
        Assert.False(screen.IsBusy);
    }

    private static SuppliersViewModel CreateScreen(ISupplierRepository repository, FakeLogger<SuppliersViewModel> logger)
    {
        var user = new TemporaryUserContext(UserRole.Admin);
        return new SuppliersViewModel(new SupplierService(repository, user), user, new Confirmation(), logger);
    }

    private sealed class Confirmation : IConfirmationService
    {
        public bool Confirm(string message) => true;
    }

    private sealed class FailingRepository(string detail) : ISupplierRepository
    {
        public IReadOnlyList<Supplier> GetAll() => throw new InvalidOperationException(detail);
        public int Add(Supplier supplier) => throw new NotSupportedException();
        public bool Update(Supplier supplier) => throw new NotSupportedException();
        public bool Delete(int id) => throw new NotSupportedException();
    }
}

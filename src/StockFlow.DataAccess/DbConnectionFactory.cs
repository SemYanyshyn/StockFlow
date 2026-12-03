using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using System.Net.Sockets;
using System.Security.Authentication;

namespace StockFlow.DataAccess;

/// <summary>Creates independent, closed connections. The caller opens and disposes each one.</summary>
public sealed class DbConnectionFactory
{
    private const string InvalidConfiguration =
        "Некоректне ConnectionStrings:StockFlow. Перевірте Host, Port (1-65535), " +
        "Database та Username і замініть демонстраційні значення у локальній конфігурації.";

    private readonly string _connectionString;
    private readonly string _host;
    private readonly int _port;
    private readonly string _database;
    private readonly ILogger<DbConnectionFactory> _logger;

    public DbConnectionFactory(IConfiguration configuration, ILogger<DbConnectionFactory>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _logger = logger ?? NullLogger<DbConnectionFactory>.Instance;
        var value = configuration.GetConnectionString("StockFlow");
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(
                "Не задано ConnectionStrings:StockFlow. Налаштуйте локальний appsettings.json " +
                "або змінну STOCKFLOW_ConnectionStrings__StockFlow.");
        }

        try
        {
            var builder = new NpgsqlConnectionStringBuilder(value);
            if (string.IsNullOrWhiteSpace(builder.Host) ||
                string.IsNullOrWhiteSpace(builder.Database) ||
                string.IsNullOrWhiteSpace(builder.Username) ||
                builder.Port is < 1 or > 65535 ||
                builder.Password == "<set-locally>")
            {
                throw new InvalidOperationException(InvalidConfiguration);
            }

            _connectionString = builder.ConnectionString;
            _host = builder.Host;
            _port = builder.Port;
            _database = builder.Database;
        }
        catch (Exception error) when (error is ArgumentException or FormatException or OverflowException)
        {
            // Provider exceptions can include configuration values. Do not retain them as InnerException.
            throw new InvalidOperationException(InvalidConfiguration);
        }
    }

    /// <summary>
    /// No network I/O occurs here. Use using/await using, then Open/OpenAsync for a data operation.
    /// A service owns any transaction shared by repositories; this factory never starts one.
    /// </summary>
    public NpgsqlConnection CreateConnection() => new(_connectionString);

    /// <summary>Opens an independent connection and logs a safe diagnostic on failure.</summary>
    internal NpgsqlConnection OpenConnection()
    {
        var connection = CreateConnection();
        try
        {
            connection.Open();
            return connection;
        }
        catch (Exception error)
        {
            connection.Dispose();
            if (error is not (NpgsqlException or TimeoutException or SocketException or IOException or AuthenticationException))
                throw;

            _logger.LogError("PostgreSQL open failed for host {Host}, port {Port}, database {Database} ({ErrorType})",
                _host, _port, _database, error.GetType().Name);
            throw new DatabaseOpenException();
        }
    }
}

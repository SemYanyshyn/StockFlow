using System.Runtime.CompilerServices;
using Microsoft.Extensions.Logging;
using Npgsql;
using StockFlow.BusinessLogic;
using StockFlow.DataAccess;
using Xunit;

namespace StockFlow.Tests;

public sealed class ErrorDiagnosticsTests
{
    private const string SensitiveMarker = "Password=error-diagnostics-secret";

    [Fact]
    public void LogFailure_UnexpectedException_WritesTypeAndStackWithoutMessage()
    {
        var logger = new FakeLogger<ErrorDiagnosticsTests>();
        var error = Capture(() => ThrowFromRepository(new InvalidOperationException(SensitiveMarker, new IOException(SensitiveMarker))));

        ErrorDiagnostics.LogFailure(logger, LogLevel.Error, "завантаження товарів", error);

        var entry = Assert.Single(logger.Entries);
        Assert.Equal(LogLevel.Error, entry.Level);
        Assert.Contains("Збій операції завантаження товарів (InvalidOperationException", entry.Message);
        Assert.Contains(nameof(ThrowFromRepository), entry.Message);
        Assert.DoesNotContain(SensitiveMarker, entry.Message);
        Assert.DoesNotContain(nameof(IOException), entry.Message);
        Assert.Null(entry.Exception);
    }

    [Fact]
    public void LogFailure_WithRecordId_WritesRecordId()
    {
        var logger = new FakeLogger<ErrorDiagnosticsTests>();

        ErrorDiagnostics.LogFailure(logger, LogLevel.Error, "видалення товару", Capture(() => throw new IOException()), 42);

        var entry = Assert.Single(logger.Entries);
        Assert.Contains("Збій операції видалення товару, запис 42 (IOException", entry.Message);
    }

    [Fact]
    public void LogFailure_PostgresException_WritesSqlStateWithoutServerMessage()
    {
        var logger = new FakeLogger<ErrorDiagnosticsTests>();
        var error = new PostgresException(SensitiveMarker, "ERROR", "ERROR", "23505");

        ErrorDiagnostics.LogFailure(logger, LogLevel.Error, "додавання категорії", error);

        var entry = Assert.Single(logger.Entries);
        Assert.Contains("SQLSTATE 23505", entry.Message);
        Assert.DoesNotContain(SensitiveMarker, entry.Message);
    }

    [Fact]
    public void LogFailure_DatabaseOpenFailure_SkipsAlreadyLoggedError()
    {
        var logger = new FakeLogger<ErrorDiagnosticsTests>();

        ErrorDiagnostics.LogFailure(logger, LogLevel.Error, "завантаження складів", new DatabaseOpenException());

        Assert.Empty(logger.Entries);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void ThrowFromRepository(Exception error) => throw error;

    private static Exception Capture(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error)
        {
            return error;
        }

        throw new InvalidOperationException("Expected an exception.");
    }
}

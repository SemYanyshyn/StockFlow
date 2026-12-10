using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace StockFlow.BusinessLogic;

public static class ErrorDiagnostics
{
    public static void LogFailure(ILogger logger, LogLevel level, string operation, Exception error, int? recordId = null)
    {
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(error);

        if (DatabaseDiagnostics.IsLoggedOpenFailure(error) || !logger.IsEnabled(level))
            return;

        var errorType = error.GetType().Name;
        var sqlState = SafeSqlState(error);
        var stack = new StackTrace(error, fNeedFileInfo: false).ToString();

        if (recordId is { } id)
        {
            logger.Log(level, "Збій операції {Operation}, запис {RecordId} ({ErrorType}, SQLSTATE {SqlState}). Стек: {SafeStack}",
                operation, id, errorType, sqlState, stack);
        }
        else
        {
            logger.Log(level, "Збій операції {Operation} ({ErrorType}, SQLSTATE {SqlState}). Стек: {SafeStack}",
                operation, errorType, sqlState, stack);
        }
    }

    private static string? SafeSqlState(Exception error)
    {
        var sqlState = (error as PostgresException)?.SqlState;
        return sqlState is { Length: 5 } && sqlState.All(c => c is >= '0' and <= '9' or >= 'A' and <= 'Z')
            ? sqlState
            : null;
    }
}

using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace StockFlow.BusinessLogic;

/// <summary>Records diagnostic context without rendering provider messages or inner exceptions.</summary>
public static class StockMovementDiagnostics
{
    public static void LogFailure(ILogger logger, LogLevel level, string operation, Exception error)
    {
        if (DatabaseDiagnostics.IsLoggedOpenFailure(error) || !logger.IsEnabled(level))
            return;

        var sqlState = (error as PostgresException)?.SqlState;
        if (sqlState is not { Length: 5 } || sqlState.Any(c => c is not (>= '0' and <= '9' or >= 'A' and <= 'Z')))
            sqlState = null;

        logger.Log(level, "Накладні: збій операції {Operation} ({ErrorType}, SQLSTATE {SqlState}). Стек: {SafeStack}",
            operation, error.GetType().Name, sqlState, new StackTrace(error, fNeedFileInfo: false).ToString());
    }
}

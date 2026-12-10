using Microsoft.Extensions.Logging;

namespace StockFlow.BusinessLogic;

public static class StockMovementDiagnostics
{
    public static void LogFailure(ILogger logger, LogLevel level, string operation, Exception error) =>
        ErrorDiagnostics.LogFailure(logger, level, operation, error);
}

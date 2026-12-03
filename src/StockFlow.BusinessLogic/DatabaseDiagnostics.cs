using StockFlow.DataAccess;

namespace StockFlow.BusinessLogic;

public static class DatabaseDiagnostics
{
    public static bool IsLoggedOpenFailure(Exception error) => error is DatabaseOpenException;
}

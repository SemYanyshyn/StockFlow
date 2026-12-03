using Npgsql;

namespace StockFlow.DataAccess;

/// <summary>An already logged PostgreSQL open failure with safe diagnostic text.</summary>
public sealed class DatabaseOpenException() : NpgsqlException("Could not open the PostgreSQL connection.");

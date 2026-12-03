using System.Data;
using Npgsql;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess;
using StockFlow.Domain;

internal static class StockMovementConcurrencyChecks
{
    private const int Repetitions = 20;
    private static readonly TimeSpan WorkerTimeout = TimeSpan.FromSeconds(10);

    public static async Task RunAsync(
        DbConnectionFactory factory,
        IStockRepository stocks,
        ICurrentUserContext employee,
        Action<bool, string> check)
    {
        var token = "parallel-last-unit-" + Guid.NewGuid().ToString("N")[..12];
        var productIds = new List<int>();
        var warehouseId = (int)Sql("SELECT min(id) FROM warehouses");
        try
        {
            for (var iteration = 0; iteration < Repetitions; iteration++)
            {
                var productId = CreateProduct(iteration);
                productIds.Add(productId);
                Execute(
                    "INSERT INTO stock(product_id, warehouse_id, quantity, min_threshold) VALUES (@product, @warehouse, 1, 0)",
                    ("product", productId),
                    ("warehouse", warehouseId));

                using var startGate = new Barrier(2);
                var transactions = new ReadCommittedTransactionFactory(factory, startGate);
                var service = new StockMovementService(
                    employee,
                    stocks,
                    new StockMovementRepository(),
                    transactions);
                var attempts = await Task.WhenAll(
                        Register(Movement(productId, "A-" + iteration), service),
                        Register(Movement(productId, "B-" + iteration), service))
                    .WaitAsync(TimeSpan.FromSeconds(WorkerTimeout.TotalSeconds + 2));

                check(attempts.Count(result => result.IsSuccess) == 1 &&
                    attempts.Count(result =>
                        !result.IsSuccess && result.Error == "Недостатньо товару на складі") == 1,
                    $"stock movement concurrency iteration {iteration + 1}: one write-off commits and one is refused for insufficient stock");
                check(Quantity(productId, warehouseId) == 0 && MovementCount(productId) == 1,
                    $"stock movement concurrency iteration {iteration + 1}: final quantity is zero and exactly one movement is stored");
            }
        }
        finally
        {
            using var connection = factory.CreateConnection();
            connection.Open();
            using var transaction = connection.BeginTransaction();
            ExecuteInTransaction(
                "DELETE FROM stock_movements WHERE product_id = ANY(@ids)",
                productIds,
                connection,
                transaction);
            ExecuteInTransaction(
                "DELETE FROM stock WHERE product_id = ANY(@ids)",
                productIds,
                connection,
                transaction);
            ExecuteInTransaction(
                "DELETE FROM products WHERE id = ANY(@ids)",
                productIds,
                connection,
                transaction);
            transaction.Commit();
        }

        async Task<StockMovementRegistrationResult> Register(StockMovement movement, StockMovementService service)
        {
            try
            {
                return await Task.Run(() => service.Register(movement)).WaitAsync(WorkerTimeout);
            }
            catch (TimeoutException error)
            {
                throw new TimeoutException(
                    $"Concurrent write-off {movement.Number} exceeded the 10-second worker timeout.",
                    error);
            }
        }

        int CreateProduct(int iteration)
        {
            using var connection = factory.CreateConnection();
            connection.Open();
            using var command = new NpgsqlCommand(
                """
                INSERT INTO products(name, unit, category_id)
                VALUES (@name, 'piece', (SELECT min(id) FROM categories))
                RETURNING id
                """,
                connection);
            command.Parameters.AddWithValue("name", token + "-" + iteration);
            return Convert.ToInt32(command.ExecuteScalar());
        }

        int Quantity(int productId, int warehouse) =>
            Convert.ToInt32(Sql(
                "SELECT quantity FROM stock WHERE product_id = @product AND warehouse_id = @warehouse",
                ("product", productId),
                ("warehouse", warehouse)));

        long MovementCount(int productId) =>
            Convert.ToInt64(Sql(
                "SELECT count(*) FROM stock_movements WHERE product_id = @product",
                ("product", productId)));

        StockMovement Movement(int productId, string suffix) => new()
        {
            Number = token + "-" + suffix,
            Type = MovementType.WriteOff,
            ProductId = productId,
            WarehouseId = warehouseId,
            UserId = employee.UserId,
            Quantity = 1,
            MovementDate = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Unspecified)
        };

        object Sql(string sql, params (string Name, object Value)[] parameters)
        {
            using var connection = factory.CreateConnection();
            connection.Open();
            using var command = new NpgsqlCommand(sql, connection);
            foreach (var (name, value) in parameters)
                command.Parameters.AddWithValue(name, value);
            return command.ExecuteScalar()!;
        }

        void Execute(string sql, params (string Name, object Value)[] parameters)
        {
            using var connection = factory.CreateConnection();
            connection.Open();
            using var command = new NpgsqlCommand(sql, connection);
            foreach (var (name, value) in parameters)
                command.Parameters.AddWithValue(name, value);
            command.ExecuteNonQuery();
        }
    }

    private static void ExecuteInTransaction(
        string sql,
        IReadOnlyCollection<int> productIds,
        NpgsqlConnection connection,
        NpgsqlTransaction transaction)
    {
        using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddWithValue("ids", productIds.ToArray());
        command.ExecuteNonQuery();
    }

    private sealed class ReadCommittedTransactionFactory(DbConnectionFactory factory, Barrier startGate)
        : IStockTransactionFactory
    {
        public IStockTransaction Begin()
        {
            var connection = factory.CreateConnection();
            ReadCommittedTransaction? scope = null;
            try
            {
                connection.Open();
                var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
                scope = new ReadCommittedTransaction(connection, transaction);
                using var command = new NpgsqlCommand("SELECT pg_current_snapshot()::text", connection, transaction)
                {
                    CommandTimeout = 5
                };
                command.ExecuteScalar();
                if (!startGate.SignalAndWait(TimeSpan.FromSeconds(6)))
                    throw new TimeoutException("Concurrent transaction start rendezvous timed out.");
                return scope;
            }
            catch
            {
                if (scope is null)
                    connection.Dispose();
                else
                    scope.Dispose();
                throw;
            }
        }
    }

    private sealed class ReadCommittedTransaction(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction) : IStockTransaction
    {
        private bool _completed;
        private bool _disposed;

        public IDbTransaction Transaction => transaction;
        public bool IsActive => !_completed && !_disposed;

        public void Commit()
        {
            transaction.Commit();
            _completed = true;
        }

        public void Rollback()
        {
            if (!IsActive)
                return;

            transaction.Rollback();
            _completed = true;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            try
            {
                if (IsActive)
                    Rollback();
            }
            finally
            {
                _disposed = true;
                try
                {
                    transaction.Dispose();
                }
                finally
                {
                    connection.Dispose();
                }
            }
        }
    }
}

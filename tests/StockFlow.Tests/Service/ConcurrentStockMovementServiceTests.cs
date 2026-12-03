using System.Data;
using System.Threading;
using StockFlow.BusinessLogic;
using StockFlow.BusinessLogic.Users;
using StockFlow.DataAccess;
using StockFlow.Domain;
using Xunit;

namespace StockFlow.Tests.Service;

public sealed class ConcurrentStockMovementServiceTests
{
    [Fact]
    public async Task ParallelWriteOffsSerializeAndRejectTheSecondWhenStockIsInsufficient()
    {
        using var fixture = new Fixture();

        var results = await Task.WhenAll(
                Task.Run(() => fixture.Service.Register(Request("parallel-1"))),
                Task.Run(() => fixture.Service.Register(Request("parallel-2"))))
            .WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(2, fixture.Transactions.BeginCount);
        Assert.Equal(2, fixture.Transactions.SynchronizedCount);
        Assert.Equal(2, fixture.Stocks.ReadCount);
        Assert.Equal(1, results.Count(result => result.IsSuccess));
        Assert.Equal(1, results.Count(result =>
            !result.IsSuccess && result.Error == "Недостатньо товару на складі"));
        Assert.Equal(0, fixture.State.Stock.Quantity);
        Assert.Single(fixture.State.Movements);
        Assert.Equal(1, fixture.Transactions.CommitCount);
        Assert.Equal(1, fixture.Transactions.RollbackCount);
    }

    private static StockMovement Request(string number) => new()
    {
        Number = number,
        Type = MovementType.WriteOff,
        ProductId = 11,
        WarehouseId = 22,
        UserId = 7,
        Quantity = 1,
        MovementDate = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Unspecified)
    };

    private sealed class Fixture : IDisposable
    {
        public FakeState State { get; } = new();
        public FakeTransactionFactory Transactions { get; }
        public FakeStockRepository Stocks { get; }
        public FakeMovementRepository Movements { get; }
        public StockMovementService Service { get; }

        public Fixture()
        {
            Transactions = new FakeTransactionFactory(State);
            Stocks = new FakeStockRepository();
            Movements = new FakeMovementRepository();
            Service = new StockMovementService(
                new FakeCurrentUserContext(),
                Stocks,
                Movements,
                Transactions);
        }

        public void Dispose()
        {
            Transactions.Dispose();
            State.Lock.Dispose();
        }
    }

    private sealed class FakeState
    {
        public SemaphoreSlim Lock { get; } = new(1, 1);
        public Stock Stock { get; set; } = new()
        {
            ProductId = 11,
            WarehouseId = 22,
            Quantity = 1,
            MinThreshold = 0
        };
        public List<StockMovement> Movements { get; } = [];
    }

    private sealed class FakeCurrentUserContext : ICurrentUserContext
    {
        public User CurrentUser { get; } = new() { Id = 7, Role = UserRole.Employee, IsActive = true };
        public int UserId => CurrentUser.Id;
        public UserRole Role => CurrentUser.Role;
        public bool IsAdmin => false;
    }

    private sealed class FakeTransactionFactory(FakeState state) : IStockTransactionFactory, IDisposable
    {
        private readonly Barrier _barrier = new(2);
        private int _beginCount;
        private int _synchronizedCount;
        private int _commitCount;
        private int _rollbackCount;

        public int BeginCount => Volatile.Read(ref _beginCount);
        public int SynchronizedCount => Volatile.Read(ref _synchronizedCount);
        public int CommitCount => Volatile.Read(ref _commitCount);
        public int RollbackCount => Volatile.Read(ref _rollbackCount);

        public IStockTransaction Begin()
        {
            Interlocked.Increment(ref _beginCount);
            var transaction = new FakeStockTransaction(state, this);
            if (!_barrier.SignalAndWait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("Concurrent fake transactions did not synchronize.");

            Interlocked.Increment(ref _synchronizedCount);
            return transaction;
        }

        public void RecordCommit() => Interlocked.Increment(ref _commitCount);
        public void RecordRollback() => Interlocked.Increment(ref _rollbackCount);
        public void Dispose() => _barrier.Dispose();
    }

    private sealed class FakeStockTransaction : IStockTransaction
    {
        private readonly FakeState _state;
        private readonly FakeTransactionFactory _factory;
        private readonly FakeDatabaseTransaction _databaseTransaction;
        private bool _hasLock;
        private bool _isActive = true;
        private Stock? _pendingStock;
        private StockMovement? _pendingMovement;

        public FakeStockTransaction(FakeState state, FakeTransactionFactory factory)
        {
            _state = state;
            _factory = factory;
            _databaseTransaction = new FakeDatabaseTransaction(this);
        }

        public IDbTransaction Transaction => _databaseTransaction;
        public bool IsActive => _isActive;

        public Stock LockAndRead()
        {
            if (!_state.Lock.Wait(TimeSpan.FromSeconds(5)))
                throw new TimeoutException("Fake stock row lock was not released.");
            _hasLock = true;
            return Copy(_state.Stock);
        }

        public void StageStock(Stock stock) => _pendingStock = Copy(stock);
        public void StageMovement(StockMovement movement) => _pendingMovement = Copy(movement);

        public void Commit()
        {
            if (_pendingStock is not null)
                _state.Stock = _pendingStock;
            if (_pendingMovement is not null)
                _state.Movements.Add(_pendingMovement);
            _isActive = false;
            _factory.RecordCommit();
            ReleaseLock();
        }

        public void Rollback()
        {
            if (!_isActive)
                return;

            _pendingStock = null;
            _pendingMovement = null;
            _isActive = false;
            _factory.RecordRollback();
            ReleaseLock();
        }

        public void Dispose()
        {
            if (_isActive)
                Rollback();
        }

        private void ReleaseLock()
        {
            if (!_hasLock)
                return;

            _hasLock = false;
            _state.Lock.Release();
        }
    }

    private sealed class FakeDatabaseTransaction : IDbTransaction
    {
        public FakeStockTransaction Owner { get; }

        public FakeDatabaseTransaction(FakeStockTransaction owner) => Owner = owner;

        public IDbConnection? Connection => null;
        public IsolationLevel IsolationLevel => IsolationLevel.Serializable;
        public void Commit() { }
        public void Rollback() { }
        public void Dispose() { }
    }

    private sealed class FakeStockRepository : IStockRepository
    {
        private int _readCount;

        public int ReadCount => Volatile.Read(ref _readCount);

        public Stock GetForUpdate(int productId, int warehouseId, IDbTransaction transaction)
        {
            Interlocked.Increment(ref _readCount);
            return ((FakeDatabaseTransaction)transaction).Owner.LockAndRead();
        }

        public void Save(Stock stock, IDbTransaction transaction)
        {
            ((FakeDatabaseTransaction)transaction).Owner.StageStock(stock);
        }

        public void UpdateMinThreshold(int productId, int warehouseId, int minThreshold) =>
            throw new NotSupportedException();

        public IReadOnlyList<Stock> GetAll(int? warehouseId = null, IDbTransaction? transaction = null) =>
            throw new NotSupportedException();
    }

    private sealed class FakeMovementRepository : IStockMovementRepository
    {
        public int Add(StockMovement movement, IDbTransaction transaction)
        {
            ((FakeDatabaseTransaction)transaction).Owner.StageMovement(movement);
            return 1;
        }
    }

    private static Stock Copy(Stock stock) => new()
    {
        ProductId = stock.ProductId,
        WarehouseId = stock.WarehouseId,
        Quantity = stock.Quantity,
        MinThreshold = stock.MinThreshold
    };

    private static StockMovement Copy(StockMovement movement) => new()
    {
        Number = movement.Number,
        Type = movement.Type,
        ProductId = movement.ProductId,
        WarehouseId = movement.WarehouseId,
        SupplierId = movement.SupplierId,
        UserId = movement.UserId,
        Quantity = movement.Quantity,
        MovementDate = movement.MovementDate,
        Note = movement.Note
    };
}

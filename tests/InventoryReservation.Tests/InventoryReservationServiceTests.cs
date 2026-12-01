using InventoryReservation.Application.Reservations;
using InventoryReservation.Domain.Inventory;
using InventoryReservation.Domain.Reservations;
using InventoryReservation.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace InventoryReservation.Tests;

public sealed class InventoryReservationServiceTests
{
    [Fact]
    public async Task Concurrent_reservations_never_oversell()
    {
        await using var database = await TestDatabase.CreateAsync(
            sku: "SKU-1",
            availableQuantity: 5);
        var service = CreateService(database);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 20)
                .Select(index => service.ReserveAsync(
                    "SKU-1",
                    1,
                    $"request-{index}",
                    CancellationToken.None)));

        Assert.Equal(5, results.Count(result => result.Status == ReservationStatus.Reserved));
        Assert.Equal(
            15,
            results.Count(result => result.Status == ReservationStatus.InsufficientStock));
        Assert.Equal(0, await database.GetAvailableQuantityAsync("SKU-1"));
    }

    [Fact]
    public async Task Repeated_idempotency_key_returns_same_result_without_decrementing_twice()
    {
        await using var database = await TestDatabase.CreateAsync(
            sku: "SKU-1",
            availableQuantity: 3);
        var service = CreateService(database);

        var first = await service.ReserveAsync(
            "SKU-1",
            2,
            "order-123",
            CancellationToken.None);
        var repeated = await service.ReserveAsync(
            "SKU-1",
            2,
            "order-123",
            CancellationToken.None);

        Assert.Equal(new ReservationResult(ReservationStatus.Reserved, "SKU-1", 2), first);
        Assert.Equal(first, repeated);
        Assert.Equal(1, await database.GetAvailableQuantityAsync("SKU-1"));
    }

    [Fact]
    public async Task Reusing_idempotency_key_with_different_input_returns_conflict()
    {
        await using var database = await TestDatabase.CreateAsync(
            sku: "SKU-1",
            availableQuantity: 5);
        var service = CreateService(database);

        var first = await service.ReserveAsync(
            "SKU-1",
            2,
            "order-456",
            CancellationToken.None);
        var repeatedWithDifferentQuantity = await service.ReserveAsync(
            "SKU-1",
            3,
            "order-456",
            CancellationToken.None);

        Assert.Equal(ReservationStatus.Reserved, first.Status);
        Assert.Equal(
            ReservationStatus.IdempotencyConflict,
            repeatedWithDifferentQuantity.Status);
        Assert.Equal(3, await database.GetAvailableQuantityAsync("SKU-1"));
    }

    [Fact]
    public async Task Concurrent_requests_with_same_key_reserve_stock_once()
    {
        await using var database = await TestDatabase.CreateAsync(
            sku: "SKU-1",
            availableQuantity: 5);
        var service = CreateService(database);

        var results = await Task.WhenAll(
            Enumerable.Range(0, 10)
                .Select(_ => service.ReserveAsync(
                    "SKU-1",
                    2,
                    "order-concurrent",
                    CancellationToken.None)));

        Assert.All(results, result =>
            Assert.Equal(ReservationStatus.Reserved, result.Status));
        Assert.All(results, result => Assert.Equal(results[0], result));
        Assert.Equal(3, await database.GetAvailableQuantityAsync("SKU-1"));
    }

    private static InventoryReservationService CreateService(TestDatabase database)
    {
        var store = new EfInventoryReservationStore(database.Factory);
        return new InventoryReservationService(store);
    }

    private sealed class TestDatabase : IAsyncDisposable
    {
        private readonly string _databasePath;

        private TestDatabase(string databasePath, TestDbContextFactory factory)
        {
            _databasePath = databasePath;
            Factory = factory;
        }

        public TestDbContextFactory Factory { get; }

        public static async Task<TestDatabase> CreateAsync(
            string sku,
            int availableQuantity)
        {
            var databasePath = Path.Combine(
                Path.GetTempPath(),
                $"inventory-reservation-{Guid.NewGuid():N}.db");
            var connectionString = new SqliteConnectionStringBuilder
            {
                DataSource = databasePath,
                DefaultTimeout = 30,
                Pooling = false
            }.ToString();
            var factory = new TestDbContextFactory(connectionString);
            var database = new TestDatabase(databasePath, factory);

            await using var db = await factory.CreateDbContextAsync();
            await db.Database.EnsureCreatedAsync();
            db.Inventory.Add(new InventoryItem
            {
                Sku = sku,
                AvailableQuantity = availableQuantity
            });
            await db.SaveChangesAsync();

            return database;
        }

        public async Task<int> GetAvailableQuantityAsync(string sku)
        {
            await using var db = await Factory.CreateDbContextAsync();
            return (await db.Inventory.SingleAsync(item => item.Sku == sku))
                .AvailableQuantity;
        }

        public ValueTask DisposeAsync()
        {
            if (File.Exists(_databasePath))
            {
                File.Delete(_databasePath);
            }

            return ValueTask.CompletedTask;
        }
    }

    private sealed class TestDbContextFactory : IDbContextFactory<InventoryDbContext>
    {
        private readonly string _connectionString;

        public TestDbContextFactory(string connectionString)
        {
            _connectionString = connectionString;
        }

        public InventoryDbContext CreateDbContext()
        {
            var options = new DbContextOptionsBuilder<InventoryDbContext>()
                .UseSqlite(_connectionString)
                .Options;
            return new InventoryDbContext(options);
        }

        public Task<InventoryDbContext> CreateDbContextAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(CreateDbContext());
        }
    }
}

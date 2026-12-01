using System.Data;
using InventoryReservation.Api.Data;
using InventoryReservation.Api.Entities;
using InventoryReservation.Api.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace InventoryReservation.Api.Services;

public sealed class InventoryReservationService : IInventoryReservationService
{
    private const int MaxContentionRetries = 3;
    private readonly IDbContextFactory<InventoryDbContext> _dbContextFactory;

    public InventoryReservationService(
        IDbContextFactory<InventoryDbContext> dbContextFactory)
    {
        _dbContextFactory = dbContextFactory;
    }

    public async Task<ReservationResult> ReserveAsync(
        string sku,
        int quantity,
        string idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sku) ||
            quantity <= 0 ||
            string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return new ReservationResult(ReservationStatus.InvalidRequest);
        }

        sku = sku.Trim();
        idempotencyKey = idempotencyKey.Trim();

        if (sku.Length > 128 || idempotencyKey.Length > 256)
        {
            return new ReservationResult(ReservationStatus.InvalidRequest);
        }

        try
        {
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    return await ReserveOnceAsync(sku, quantity, idempotencyKey, ct);
                }
                catch (Exception exception) when (
                    attempt < MaxContentionRetries &&
                    IsSqliteContention(exception))
                {
                    var delay = TimeSpan.FromMilliseconds(50 * (1 << attempt));
                    await Task.Delay(delay, ct);
                }
            }
        }
        catch (DbUpdateException)
        {
            var previousResult = await FindByIdempotencyKeyAsync(idempotencyKey, ct);
            if (previousResult is null)
            {
                throw;
            }

            return MatchExistingRequest(previousResult, sku, quantity);
        }
    }

    private static bool IsSqliteContention(Exception exception)
    {
        for (Exception? current = exception;
             current is not null;
             current = current.InnerException)
        {
            if (current is SqliteException sqliteException &&
                (sqliteException.SqliteErrorCode == 5 ||
                 sqliteException.SqliteErrorCode == 6))
            {
                return true;
            }
        }

        return false;
    }

    private static ReservationResult MatchExistingRequest(
        ReservationResult existing,
        string sku,
        int quantity)
    {
        return existing.Sku == sku && existing.Quantity == quantity
            ? existing
            : new ReservationResult(
                ReservationStatus.IdempotencyConflict,
                sku,
                quantity);
    }

    private async Task<ReservationResult?> FindByIdempotencyKeyAsync(
        string idempotencyKey,
        CancellationToken ct)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
        var record = await db.Reservations
            .AsNoTracking()
            .SingleOrDefaultAsync(
                reservation => reservation.IdempotencyKey == idempotencyKey,
                ct);

        return record?.ToResult();
    }

    private async Task<ReservationResult> ReserveOnceAsync(
        string sku,
        int quantity,
        string idempotencyKey,
        CancellationToken ct)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct);
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            ct);

        var existing = await db.Reservations
            .AsNoTracking()
            .SingleOrDefaultAsync(
                reservation => reservation.IdempotencyKey == idempotencyKey,
                ct);

        if (existing is not null)
        {
            var existingResult = existing.ToResult();
            var repeatedResult = MatchExistingRequest(existingResult, sku, quantity);
            await transaction.CommitAsync(ct);
            return repeatedResult;
        }

        var changedRows = await db.Inventory
            .Where(item => item.Sku == sku && item.AvailableQuantity >= quantity)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(
                    item => item.AvailableQuantity,
                    item => item.AvailableQuantity - quantity),
                ct);

        ReservationResult result;
        if (changedRows == 1)
        {
            result = new ReservationResult(ReservationStatus.Reserved, sku, quantity);
        }
        else
        {
            var item = await db.Inventory
                .AsNoTracking()
                .SingleOrDefaultAsync(inventoryItem => inventoryItem.Sku == sku, ct);

            result = item is null
                ? new ReservationResult(ReservationStatus.SkuNotFound, sku, quantity)
                : new ReservationResult(
                    ReservationStatus.InsufficientStock,
                    sku,
                    quantity,
                    item.AvailableQuantity);
        }

        db.Reservations.Add(new Reservation
        {
            IdempotencyKey = idempotencyKey,
            Sku = sku,
            Quantity = quantity,
            Status = result.Status,
            AvailableQuantity = result.AvailableQuantity
        });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }
}

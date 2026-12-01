using InventoryReservation.Api.Models;

namespace InventoryReservation.Api.Services;

public interface IInventoryReservationService
{
    Task<ReservationResult> ReserveAsync(
        string sku,
        int quantity,
        string idempotencyKey,
        CancellationToken ct);
}

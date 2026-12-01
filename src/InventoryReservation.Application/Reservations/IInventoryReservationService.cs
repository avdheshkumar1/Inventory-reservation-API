using InventoryReservation.Domain.Reservations;

namespace InventoryReservation.Application.Reservations;

public interface IInventoryReservationService
{
    Task<ReservationResult> ReserveAsync(
        string sku,
        int quantity,
        string idempotencyKey,
        CancellationToken ct);
}

using InventoryReservation.Domain.Reservations;

namespace InventoryReservation.Application.Reservations;

public interface IInventoryReservationStore
{
    Task<ReservationResult> ReserveAtomicallyAsync(
        string sku,
        int quantity,
        string idempotencyKey,
        CancellationToken ct);
}

using InventoryReservation.Domain.Reservations;

namespace InventoryReservation.Application.Reservations;

public sealed class InventoryReservationService : IInventoryReservationService
{
    private readonly IInventoryReservationStore _reservationStore;

    public InventoryReservationService(IInventoryReservationStore reservationStore)
    {
        _reservationStore = reservationStore;
    }

    public Task<ReservationResult> ReserveAsync(
        string sku,
        int quantity,
        string idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(sku) ||
            quantity <= 0 ||
            string.IsNullOrWhiteSpace(idempotencyKey))
        {
            return Task.FromResult(
                new ReservationResult(ReservationStatus.InvalidRequest));
        }

        sku = sku.Trim();
        idempotencyKey = idempotencyKey.Trim();

        if (sku.Length > 128 || idempotencyKey.Length > 256)
        {
            return Task.FromResult(
                new ReservationResult(ReservationStatus.InvalidRequest));
        }

        return _reservationStore.ReserveAtomicallyAsync(
            sku,
            quantity,
            idempotencyKey,
            ct);
    }
}

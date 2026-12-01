namespace InventoryReservation.Domain.Reservations;

public enum ReservationStatus
{
    Reserved,
    InvalidRequest,
    SkuNotFound,
    InsufficientStock,
    IdempotencyConflict
}

public sealed record ReservationResult(
    ReservationStatus Status,
    string? Sku = null,
    int Quantity = 0,
    int? AvailableQuantity = null);

using InventoryReservation.Api.Models;

namespace InventoryReservation.Api.Entities;

public sealed class Reservation
{
    public string IdempotencyKey { get; set; } = "";
    public string Sku { get; set; } = "";
    public int Quantity { get; set; }
    public ReservationStatus Status { get; set; }
    public int? AvailableQuantity { get; set; }

    public ReservationResult ToResult() =>
        new(Status, Sku, Quantity, AvailableQuantity);
}

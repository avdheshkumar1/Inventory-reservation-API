namespace InventoryReservation.Api.Entities;

public sealed class Inventory
{
    public string Sku { get; set; } = "";
    public int AvailableQuantity { get; set; }
}

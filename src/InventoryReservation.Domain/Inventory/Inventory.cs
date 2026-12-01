namespace InventoryReservation.Domain.Inventory;

public sealed class InventoryItem
{
    public string Sku { get; set; } = "";
    public int AvailableQuantity { get; set; }
}

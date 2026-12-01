using System.ComponentModel.DataAnnotations;

namespace InventoryReservation.Api.Models;

public sealed class ReservationRequest
{
    [Required]
    [StringLength(128, MinimumLength = 1)]
    public string Sku { get; set; } = "";

    [Range(1, int.MaxValue)]
    public int Quantity { get; set; }
}

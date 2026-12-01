using System.ComponentModel.DataAnnotations;
using InventoryReservation.Application.Reservations;
using InventoryReservation.Domain.Reservations;
using InventoryReservation.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace InventoryReservation.Api.Controllers;

[ApiController]
[Route("api/inventory")]
public sealed class InventoryController : ControllerBase
{
    private readonly IInventoryReservationService _reservationService;

    public InventoryController(IInventoryReservationService reservationService)
    {
        _reservationService = reservationService;
    }

    [HttpPost("reservations")]
    [ProducesResponseType(typeof(ReservationResult), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ReservationResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ReservationResult), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ReservationResult), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ReservationResult>> ReserveAsync(
        [FromBody] ReservationRequest request,
        [FromHeader(Name = "Idempotency-Key"), Required] string? idempotencyKey,
        CancellationToken ct)
    {
        var result = await _reservationService.ReserveAsync(
            request.Sku,
            request.Quantity,
            idempotencyKey ?? "",
            ct);

        switch (result.Status)
        {
            case ReservationStatus.Reserved:
                return StatusCode(StatusCodes.Status201Created, result);
            case ReservationStatus.InvalidRequest:
                return BadRequest(result);
            case ReservationStatus.SkuNotFound:
                return NotFound(result);
            case ReservationStatus.InsufficientStock:
            case ReservationStatus.IdempotencyConflict:
                return Conflict(result);
            default:
                throw new InvalidOperationException(
                    $"Unsupported reservation status: {result.Status}");
        }
    }
}

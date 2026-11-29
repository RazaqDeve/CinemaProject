using System.Security.Claims;
using BookingService.DTOs.Booking;
using BookingService.Entities.Enum;
using BookingService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BookingService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BookingController : ControllerBase
{
    private readonly IBookingService _bookingService;
    private readonly ILogger<BookingController> _logger;

    public BookingController(
        IBookingService bookingService,
        ILogger<BookingController> logger)
    {
        _bookingService = bookingService;
        _logger = logger;
    }

    // Create Booking
    [HttpPost]
    public async Task<IActionResult> CreateAsync(
        [FromBody] CreateBookingDto dto,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Forbid();

        if (dto.ShowtimeId == Guid.Empty)
            return BadRequest("Invalid ShowtimeId.");

        try
        {
            var result = await _bookingService.CreateAsync(
                userId,
                dto,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetByIdAsync),
                new { id = result.Id },
                result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Error communicating with CatalogService");

            return StatusCode(503, "CatalogService is unavailable.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating booking");

            return StatusCode(500, "An error occurred while creating booking.");
        }
    }

    // Get Booking By Id
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Forbid();

        if (id == Guid.Empty)
            return BadRequest();

        try
        {
            var booking = await _bookingService.GetByIdAsync(
                id,
                cancellationToken);

            if (booking == null || booking.UserId != userId)
                return NotFound();

            return Ok(booking);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting booking {BookingId}", id);

            return StatusCode(500);
        }
    }

    // Get Current User Bookings
    [HttpGet("my-bookings")]
    public async Task<IActionResult> GetMyBookingsAsync(
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Forbid();

        try
        {
            var bookings = await _bookingService.GetByUserIdAsync(
                userId,
                cancellationToken);

            return Ok(bookings);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user bookings");

            return StatusCode(500);
        }
    }

    // Get Seats By Showtime
    [HttpGet("showtime/{showtimeId:guid}/seats")]
    public async Task<IActionResult> GetSeatsByShowtimeAsync(
        Guid showtimeId,
        CancellationToken cancellationToken)
    {
        if (showtimeId == Guid.Empty)
            return BadRequest();

        try
        {
            var seats = await _bookingService.GetSeatsByShowtimeAsync(
                showtimeId,
                cancellationToken);

            return Ok(seats);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Error getting seats for showtime {ShowtimeId}",
                showtimeId);

            return StatusCode(500);
        }
    }

    // Cancel Booking
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> CancelAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Forbid();

        if (id == Guid.Empty)
            return BadRequest();

        try
        {
            // First, check booking existence and ownership
            var booking = await _bookingService.GetByIdAsync(
                id,
                cancellationToken);

            if (booking == null || booking.UserId != userId)
                return NotFound();

            if (booking.Status != BookingStatus.Pending)
            {
                return Conflict(
                    "Only pending bookings can be cancelled.");
            }

            var result = await _bookingService.CancelAsync(
                id,
                userId,
                cancellationToken);

            if (!result)
                return Conflict("Booking could not be cancelled.");

            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling booking {BookingId}", id);

            return StatusCode(500);
        }
    }

    // Get UserId From JWT
    private bool TryGetCurrentUserId(out Guid userId)
    {
        var userIdValue =
            User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue("userId");

        return Guid.TryParse(userIdValue, out userId)
               && userId != Guid.Empty;
    }
}
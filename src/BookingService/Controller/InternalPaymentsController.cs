using BookingService.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentService.Dtos;

namespace BookingService.Controller
{
    [ApiController]
    [Route("api/internal/bookings")]
    [Authorize(Policy = "PaymentService")]
    public class InternalPaymentsController : ControllerBase
    {
        private readonly IBookingService _bookingService;
        private readonly ILogger<InternalPaymentsController> _logger;

        public InternalPaymentsController(
            IBookingService bookingService,
            ILogger<InternalPaymentsController> logger
        )
        {
            _bookingService = bookingService;
            _logger = logger;
        }

        [HttpPost("{bookingId:guid}/confirm-payment")]
        public async Task<IActionResult> ConfirmPaymentAsync(
            Guid bookingId,
            [FromBody] ConfirmBookingPaymentDto dto,
            CancellationToken cancellationToken
        )
        {
            if (bookingId == Guid.Empty || dto.PaymentId == Guid.Empty || dto.Amount <= 0)
            {
                return BadRequest("Invalid payment confirmation data.");
            }

            try
            {
                await _bookingService.ConfirmPaymentAsync(bookingId, dto, cancellationToken);

                return NoContent();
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
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error confirming payment for booking {BookingId}", bookingId);

                return StatusCode(500);
            }
        }

        [HttpGet("{bookingId:guid}/payment-info")]
        public async Task<IActionResult> GetPaymentInfoAsync(Guid bookingId, CancellationToken cancellationToken)
        {
            if (bookingId == Guid.Empty) return BadRequest();

            var booking = await _bookingService.GetByIdAsync(bookingId, cancellationToken);

            if (booking == null)
                return NotFound();

            return Ok(
                new
                {
                    Id = booking.Id,
                    UserId = booking.UserId,
                    ShowtimeId = booking.ShowtimeId,
                    TotalPrice = booking.TotalPrice,
                    Status = (int)booking.Status,
                }
            );
        }
    }
}

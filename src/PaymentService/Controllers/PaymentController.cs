using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PaymentService.Dtos;
using PaymentService.Services;

namespace PaymentService.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class PaymentController : ControllerBase
{
    private readonly IPaymentService _paymentService;
    private readonly ILogger<PaymentController> _logger;

    public PaymentController(IPaymentService paymentService, ILogger<PaymentController> logger)
    {
        _paymentService = paymentService;
        _logger = logger;
    }

    // 1. Create Payment
    [HttpPost]
    public async Task<IActionResult> CreatePaymentAsync(
        [FromBody] CreatePaymentRequestDto dto,
        CancellationToken cancellationToken
    )
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        if (dto.BookingId == Guid.Empty)
            return BadRequest("Invalid BookingId.");

        try
        {
            var result = await _paymentService.CreatePaymentAsync(userId, dto, cancellationToken);

            return CreatedAtAction(nameof(GetByIdAsync), new { id = result.PaymentId }, result);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (KeyNotFoundException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new { message = ex.Message });
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Communication with another service failed.");

            return StatusCode(503, new { message = "A dependent service is unavailable." });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating payment.");

            return StatusCode(500);
        }
    }

    // 2. Zibal Callback
    [AllowAnonymous]
    [HttpGet("callback")]
    public async Task<IActionResult> CallbackAsync(
        [FromQuery] long? trackId,
        CancellationToken cancellationToken
    )
    {
        if (!trackId.HasValue || trackId.Value <= 0)
            return BadRequest("Invalid trackId.");

        try
        {
            var result = await _paymentService.ProcessCallbackAsync(
                trackId.Value,
                cancellationToken
            );

            return Ok(new { message = "Payment processed successfully.", payment = result });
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
            _logger.LogError(ex, "Communication error during payment callback.");

            return StatusCode(
                503,
                new { message = "Payment verification service is unavailable." }
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing Zibal callback.");

            return StatusCode(500);
        }
    }

    // 3. Get Payment By Id
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId))
            return Unauthorized();

        if (id == Guid.Empty)
            return BadRequest("Invalid PaymentId.");

        try
        {
            var payment = await _paymentService.GetByIdAsync(id, userId, cancellationToken);

            if (payment == null)
                return NotFound();

            return Ok(payment);
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "BookingService communication failed.");

            return StatusCode(503);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting payment {PaymentId}", id);

            return StatusCode(500);
        }
    }

    // Extract UserId from JWT
    private bool TryGetCurrentUserId(out Guid userId)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue("sub")
            ?? User.FindFirstValue("userId");

        return Guid.TryParse(userIdValue, out userId) && userId != Guid.Empty;
    }
}

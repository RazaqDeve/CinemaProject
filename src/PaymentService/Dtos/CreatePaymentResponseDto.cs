
using PaymentService.Entities.Enum;

namespace PaymentService.Dtos
{
    public class CreatePaymentResponseDto
    {
    public Guid PaymentId { get; set; }

    public Guid BookingId { get; set; }

    public decimal Amount { get; set; }

    public PaymentStatus Status { get; set; }

    public string PaymentUrl { get; set; } = string.Empty;
    }
}
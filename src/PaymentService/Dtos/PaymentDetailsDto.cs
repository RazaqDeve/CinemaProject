
using PaymentService.Entities.Enum;

namespace PaymentService.Dtos
{
    public class PaymentDetailsDto
    {
        public Guid Id { get; set; }

    public Guid BookingId { get; set; }

    public decimal Amount { get; set; }

    public PaymentStatus Status { get; set; }

    public string Provider { get; set; } = string.Empty;

    public string? TransactionId { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? PaidAt { get; set; }
    }
}
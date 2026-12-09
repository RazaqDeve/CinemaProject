
using System.ComponentModel.DataAnnotations;

namespace PaymentService.Dtos
{
    public class CreatePaymentRequestDto
    {
    [Required]
    public Guid BookingId { get; set; }
    }
}
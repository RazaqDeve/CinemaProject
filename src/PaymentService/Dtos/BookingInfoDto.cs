

namespace PaymentService.Dtos
{
    public class BookingInfoDto
    {
    public Guid Id { get; set; }

    public Guid UserId { get; set; }

    public Guid ShowtimeId { get; set; }

    public decimal TotalPrice { get; set; }

    public int Status { get; set; }
    }
}
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PaymentService.Dtos;

namespace PaymentService.Services.BookingClient
{
    public interface IBookingClient
    {
        Task<BookingInfoDto?> GetBookingInfoAsync(
            Guid bookingId,
            CancellationToken cancellationToken = default
        );

        Task ConfirmPaymentAsync(
            Guid bookingId,
            Guid paymentId,
            decimal amount,
            CancellationToken cancellationToken = default
        );
    }
}

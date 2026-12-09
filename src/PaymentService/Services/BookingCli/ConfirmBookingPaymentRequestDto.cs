using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PaymentService.Services.BookingClient
{
    public class ConfirmBookingPaymentRequestDto
    {
        public Guid PaymentId { get; set; }

        public decimal Amount { get; set; }
    }
}

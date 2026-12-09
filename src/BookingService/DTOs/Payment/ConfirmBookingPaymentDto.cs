using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PaymentService.Dtos
{
    public class ConfirmBookingPaymentDto
    {
        
      public Guid PaymentId { get; set; }

      public decimal Amount { get; set; }

    }
}
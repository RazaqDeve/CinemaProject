using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PaymentService.Services
{
    public class ZibalOptions
    {
        public const string SectionName = "Zibal";

        public string Merchant { get; set; } = string.Empty;

        public string CallbackUrl { get; set; } = string.Empty;

        public int AmountToRialMultiplier { get; set; } = 1;
    }
}

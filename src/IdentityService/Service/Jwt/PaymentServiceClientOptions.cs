using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Service.Jwt
{
    public class PaymentServiceClientOptions
    {
        public const string SectionName = "ServiceAuthentication:PaymentService";

        public string ClientId { get; set; } = string.Empty;

        public string ClientSecret { get; set; } = string.Empty;
    }
}

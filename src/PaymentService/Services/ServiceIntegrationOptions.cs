using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace PaymentService.Services
{
    public class ServiceIntegrationOptions
    {
        public const string SectionName = "ServiceIntegration";

        public string IdentityBaseUrl { get; set; } = string.Empty;

        public string BookingBaseUrl { get; set; } = string.Empty;

        public string TokenPath { get; set; } = "api/internal/auth/token";

        public string ClientId { get; set; } = string.Empty;

        public string ClientSecret { get; set; } = string.Empty;
    }
}

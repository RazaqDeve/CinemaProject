using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IdentityService.Service.Jwt
{
    public class JwtOptions
    {
        public const string SectionName = "Jwt";

        public string Issuer { get; set; } = string.Empty;

        public string Audience { get; set; } = string.Empty;

        public string SigningKey { get; set; } = string.Empty;

        public int AccessTokenMinutes { get; set; }

        public string ServiceAudience { get; set; } = string.Empty;

        public int ServiceTokenMinutes { get; set; } = 5;
    }
}

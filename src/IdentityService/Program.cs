using System.Security.Claims;
using System.Threading.RateLimiting;
using IdentityService.Data;
using IdentityService.Models;
using IdentityService.Service;
using IdentityService.Service.Jwt;
using IdentityService.Service.MeliPayamak;
using IdentityService.Service.OtpRedis;
using IdentityService.Service.OtpRedis.SmsOtp;
using IdentityService.Service.SmsOtp;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// ----------------------------------
// Database Configuration
// ----------------------------------

builder.Services.AddDbContext<IdentityDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
);

// ----------------------------------
// Identity Configuration
// ----------------------------------

builder
    .Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.User.RequireUniqueEmail = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<IdentityDbContext>()
    .AddSignInManager();

// ----------------------------------
// Redis Configuration
// ----------------------------------

var redisConnectionString = builder.Configuration.GetConnectionString("Redis")
    ?? throw new InvalidOperationException("Redis connection string is not configured.");

builder.Services.AddSingleton<IConnectionMultiplexer>(_ =>
    ConnectionMultiplexer.Connect(redisConnectionString)
);

// ----------------------------------
// https://www.melipayamak.com/ Options
// ----------------------------------

builder.Services.Configure<MeliPayamakOptions>(builder.Configuration.GetSection("MeliPayamak"));

builder.Services.AddHttpClient<ISmsSender, MeliPayamakSender>(client =>
{
    client.BaseAddress = new Uri("https://rest.payamak-panel.com/");

    client.Timeout = TimeSpan.FromSeconds(15);
});

// ----------------------------------
// OTP Services
// ----------------------------------

builder.Services.AddSingleton<OtpHashHelper>();

builder.Services.AddScoped<IOtpService, OtpService>();

// ----------------------------------
// Controllers & Swagger
// ----------------------------------

builder.Services.AddControllers();

builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen();

// ----------------------------------
// Rate Limiting
// ----------------------------------

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // OTP Request: 10 requests per IP per minute

    options.AddPolicy("otp-request-by-ip", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 10,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            }
        )
    );

    // OTP Verify: 20 requests per IP per minute

    options.AddPolicy("otp-verify-by-ip", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true,
            }
        )
    );
});

// JWT Configuration

var jwtSection = builder.Configuration.GetSection(JwtOptions.SectionName);

var jwtOptions = jwtSection.Get<JwtOptions>()
    ?? throw new InvalidOperationException("JWT configuration is missing.");

var signingKeyString = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("JWT SigningKey is missing.");

byte[] signingKeyBytes;

try
{
    signingKeyBytes = Convert.FromBase64String(signingKeyString);
}
catch (FormatException)
{
    throw new InvalidOperationException("JWT SigningKey must be valid Base64.");
}

if (signingKeyBytes.Length < 32)
{
    throw new InvalidOperationException("JWT SigningKey must be at least 32 bytes.");
}

var signingKey = new SymmetricSecurityKey(signingKeyBytes);

builder.Services.Configure<JwtOptions>(jwtSection);

builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();

// Authentication

builder
    .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,

            ValidateLifetime = true,

            ClockSkew = TimeSpan.FromSeconds(30),

            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role,
        };
    });

builder.Services.AddOptions<PaymentServiceClientOptions>()
    .Bind(builder.Configuration.GetSection(PaymentServiceClientOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.ClientId) && !string.IsNullOrWhiteSpace(o.ClientSecret),
        "PaymentService credentials are not configured."
    )
    .ValidateOnStart();

builder.Services.AddAuthorization();

var app = builder.Build();

// ----------------------------------
// HTTP Pipeline
// ----------------------------------

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseRouting();

app.UseRateLimiter();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllers();

app.Run();

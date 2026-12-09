using BookingService.Context;
using BookingService.Services.Interfaces;
using BookingService.Services.Serivce;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Security.Claims;


var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<BookingDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
);

var catalogBaseUrl = builder.Configuration["Services:CatalogService:BaseUrl"]
    ?? throw new InvalidOperationException("CatalogService BaseUrl is not configured.");

builder.Services.AddHttpClient<ICatalogClient, CatalogClient>(client =>
{
    client.BaseAddress = new Uri(catalogBaseUrl);
});

builder.Services.AddScoped<IBookingService, BokingService>();

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var issuer = builder.Configuration["Jwt:Issuer"]
    ?? throw new InvalidOperationException("JWT Issuer is missing.");

var userAudience = builder.Configuration["Jwt:Audience"]
    ?? throw new InvalidOperationException("JWT Audience is missing.");

var serviceAudience = builder.Configuration["Jwt:ServiceAudience"]
    ?? throw new InvalidOperationException("JWT ServiceAudience is missing.");

var signingKeyValue = builder.Configuration["Jwt:SigningKey"]
    ?? throw new InvalidOperationException("JWT SigningKey is missing.");

var signingKey = new SymmetricSecurityKey(Convert.FromBase64String(signingKeyValue));

builder
    .Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "UserBearer";
        options.DefaultChallengeScheme = "UserBearer";
    })
    .AddJwtBearer("UserBearer", options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,

            ValidateAudience = true,
            ValidAudience = userAudience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    })
    .AddJwtBearer("ServiceBearer", options =>
    {
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = issuer,

            ValidateAudience = true,
            ValidAudience = serviceAudience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,

            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("PaymentService", policy =>
    {
        policy.AddAuthenticationSchemes("ServiceBearer");

        policy.RequireAuthenticatedUser();

        policy.RequireClaim("client_id", "payment-service");
    });
});

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();
app.UseAuthentication();

app.MapControllers();

app.Run();

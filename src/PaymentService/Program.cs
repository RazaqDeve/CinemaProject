using Microsoft.EntityFrameworkCore;
using PaymentService.Context;
using PaymentService.Services;
using PaymentService.Services.BookingClient;
using PaymentService.Services.Identity;



var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<PaymentDbContext>(Options =>
    Options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"))
);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

builder
    .Services.AddOptions<ZibalOptions>()
    .Bind(builder.Configuration.GetSection(ZibalOptions.SectionName))
    .Validate(o => !string.IsNullOrWhiteSpace(o.Merchant), "Zibal Merchant is required.")
    .Validate(
        o =>
            Uri.TryCreate(o.CallbackUrl, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp),
        "Zibal CallbackUrl must be a valid HTTP or HTTPS URL."
    )
    .Validate(o => o.AmountToRialMultiplier > 0, "AmountToRialMultiplier must be positive.")
    .ValidateOnStart();

builder.Services.AddHttpClient<IZibalGateway, ZibalGateway>(client =>
{
    client.BaseAddress = new Uri("https://gateway.zibal.ir/");
    client.Timeout = TimeSpan.FromSeconds(30);
});

//
builder
    .Services.AddOptions<ServiceIntegrationOptions>()
    .Bind(builder.Configuration.GetSection(ServiceIntegrationOptions.SectionName))
    .Validate(
        o => Uri.TryCreate(o.IdentityBaseUrl, UriKind.Absolute, out _),
        "Invalid IdentityService BaseUrl."
    )
    .Validate(
        o => Uri.TryCreate(o.BookingBaseUrl, UriKind.Absolute, out _),
        "Invalid BookingService BaseUrl."
    )
    .Validate(
        o => !string.IsNullOrWhiteSpace(o.ClientId) && !string.IsNullOrWhiteSpace(o.ClientSecret),
        "Service credentials are missing."
    )
    .ValidateOnStart();

builder.Services.AddHttpClient("IdentityService", (serviceProvider, client) =>
{
    var options = serviceProvider
        .GetRequiredService<Microsoft.Extensions.Options.IOptions<ServiceIntegrationOptions>>()
        .Value;

    client.BaseAddress = new Uri(options.IdentityBaseUrl);
    client.Timeout = TimeSpan.FromSeconds(15);
});

builder.Services.AddSingleton<IServiceTokenProvider, IdentityServiceTokenProvider>();

builder.Services.AddHttpClient<IBookingClient, BookingClient>(
    (serviceProvider, client) =>
    {
        var options = serviceProvider
            .GetRequiredService<Microsoft.Extensions.Options.IOptions<ServiceIntegrationOptions>>()
            .Value;

        client.BaseAddress = new Uri(options.BookingBaseUrl);
        client.Timeout = TimeSpan.FromSeconds(20);
    }
);

builder.Services.AddScoped<IPaymentService, global::PaymentService.Services.PaymentService>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

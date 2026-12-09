using PaymentService.Services.ZibalModels;

namespace PaymentService.Services
{
    public interface IZibalGateway
    {
        Task<ZibalRequestResponseDto> RequestPaymentAsync(long amountInRials, string orderId, CancellationToken cancellationToken = default);

        Task<ZibalVerifyResponseDto> VerifyPaymentAsync(long trackId, CancellationToken cancellationToken = default);
    }
}

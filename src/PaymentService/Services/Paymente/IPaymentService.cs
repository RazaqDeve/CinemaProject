using System;
using PaymentService.Dtos;

namespace PaymentService.Services
{
    public interface IPaymentService
    {
        Task<CreatePaymentResponseDto> CreatePaymentAsync(Guid userId, CreatePaymentRequestDto dto, CancellationToken cancellationToken = default
        );

        Task<PaymentDetailsDto> ProcessCallbackAsync(long trackId, CancellationToken cancellationToken = default);

        Task<PaymentDetailsDto?> GetByIdAsync(Guid paymentId, Guid userId, CancellationToken cancellationToken = default
        );
    }
}

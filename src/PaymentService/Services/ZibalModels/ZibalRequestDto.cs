using System.Text.Json.Serialization;

namespace PaymentService.Services.ZibalModels
{
    public class ZibalRequestDto
    {
        [JsonPropertyName("merchant")]
        public string Merchant { get; set; } = string.Empty;

        [JsonPropertyName("amount")]
        public long Amount { get; set; }

        [JsonPropertyName("callbackUrl")]
        public string CallbackUrl { get; set; } = string.Empty;

        [JsonPropertyName("description")]
        public string Description { get; set; } = string.Empty;

        [JsonPropertyName("orderId")]
        public string OrderId { get; set; } = string.Empty;
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;


namespace PaymentService.Services.ZibalModels
{
    public class ZibalVerifyResponseDto
    {
        [JsonPropertyName("result")]
        public int Result { get; set; }

        [JsonPropertyName("amount")]
        public long? Amount { get; set; }

        [JsonPropertyName("refNumber")]
        public JsonElement? RefNumber { get; set; }

        [JsonPropertyName("paidAt")]
        public DateTime? PaidAt { get; set; }

        [JsonPropertyName("status")]
        public int? Status { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}

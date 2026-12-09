using System.Text.Json.Serialization;

namespace PaymentService.Services.ZibalModels
{
    public class ZibalVerifyRequestDto
    {
        [JsonPropertyName("merchant")]
        public string Merchant { get; set; } = string.Empty;

        [JsonPropertyName("trackId")]
        public long TrackId { get; set; }
    }
}

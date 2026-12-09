using System.Text.Json.Serialization;


namespace PaymentService.Services.ZibalModels
{
    public class ZibalRequestResponseDto
    {
        [JsonPropertyName("result")]
        public int Result { get; set; }

        [JsonPropertyName("trackId")]
        public long TrackId { get; set; }

        [JsonPropertyName("message")]
        public string? Message { get; set; }
    }
}

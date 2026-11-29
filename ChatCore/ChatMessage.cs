using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChatCore
{
    public enum MessageType
    {
        Join,
        Leave,
        RoomMessage,
        PrivateMessage,
        ChangeRoom,
        System,
        Error,
        UserList
    }

    public sealed class ChatMessage
    {
        public MessageType Type { get; set; }
        public string Sender { get; set; } = string.Empty;
        public string Recipient { get; set; } = string.Empty;
        public string Room { get; set; } = "#genel";
        public string Content { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.Now;
        public List<string>? Users { get; set; }
        public List<string>? Rooms { get; set; }

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Converters = { new JsonStringEnumConverter() }
        };

        public static string NormalizeRoomName(string? rawRoom, string fallback = "#genel")
        {
            string trimmed = (rawRoom ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(trimmed))
                return fallback;

            trimmed = trimmed.Replace(" ", "-");
            return trimmed.StartsWith('#') ? trimmed.ToLowerInvariant() : $"#{trimmed.ToLowerInvariant()}";
        }

        public string Serialize()
        {
            return JsonSerializer.Serialize(this, JsonOptions);
        }

        public static ChatMessage? Deserialize(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                return JsonSerializer.Deserialize<ChatMessage>(json, JsonOptions);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public string ToDisplayLine()
        {
            string time = Timestamp.ToString("HH:mm:ss");
            return Type switch
            {
                MessageType.PrivateMessage => $"[{time}] [ÖZEL] {Sender} -> {Recipient}: {Content}",
                MessageType.RoomMessage => $"[{time}] [{Room}] {Sender}: {Content}",
                MessageType.System => $"[{time}] [SİSTEM] {Content}",
                MessageType.Error => $"[{time}] [HATA] {Content}",
                _ => $"[{time}] {Sender}: {Content}"
            };
        }
    }
}


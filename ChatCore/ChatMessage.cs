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
            try
            {
                return JsonSerializer.Serialize(this, JsonOptions);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Mesaj JSON formatına dönüştürülemedi: {ex.Message}", ex);
            }
        }

        public static ChatMessage? Deserialize(string? json)
        {
            TryDeserialize(json, out ChatMessage? message, out _);
            return message;
        }

        public static bool TryDeserialize(string? json, out ChatMessage? message, out string? errorMessage)
        {
            message = null;
            errorMessage = null;

            if (string.IsNullOrWhiteSpace(json))
            {
                errorMessage = "Boş mesaj paketi alındı.";
                return false;
            }

            try
            {
                message = JsonSerializer.Deserialize<ChatMessage>(json, JsonOptions);
                if (message is null)
                {
                    errorMessage = "Mesaj paketi çözümlenemedi (boş içerik).";
                    return false;
                }

                return true;
            }
            catch (JsonException ex)
            {
                errorMessage = $"Geçersiz JSON mesaj biçimi: {ex.Message}";
                return false;
            }
            catch (NotSupportedException ex)
            {
                errorMessage = $"Desteklenmeyen mesaj biçimi: {ex.Message}";
                return false;
            }
            catch (Exception ex)
            {
                errorMessage = $"Mesaj çözümlenirken beklenmeyen hata oluştu: {ex.Message}";
                return false;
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

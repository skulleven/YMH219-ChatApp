using System.Net;
using System.Text.Json;
using ChatCore;

namespace ChatServerApp
{
    public sealed class ServerConfig
    {
        public string BindAddress { get; set; } = "0.0.0.0";
        public int Port { get; set; } = 5000;
        public List<string> DefaultRooms { get; set; } = ["#genel", "#yazilim", "#sohbet"];
        public int MaxClients { get; set; } = 50;
        public bool SaveLogsToFile { get; set; } = false;
        public string LogFilePath { get; set; } = "server-logs.txt";

        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        public static string DefaultConfigPath =>
            Path.Combine(AppContext.BaseDirectory, "serverconfig.json");

        public IPAddress ResolveBindIpAddress()
        {
            if (string.IsNullOrWhiteSpace(BindAddress) || BindAddress.Trim() == "0.0.0.0")
                return IPAddress.Any;

            if (IPAddress.TryParse(BindAddress.Trim(), out IPAddress? parsed))
                return parsed;

            throw new FormatException(
                $"JSON dosyasındaki BindAddress ('{BindAddress}') geçerli bir IP adresi değil. Örnek: '0.0.0.0' veya '127.0.0.1'.");
        }

        public List<string> GetNormalizedRooms()
        {
            var rooms = (DefaultRooms ?? [])
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Select(r => ChatMessage.NormalizeRoomName(r))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (rooms.Count == 0)
                rooms.Add("#genel");

            return rooms;
        }

        public static ServerConfig LoadOrCreate(string? configPath = null)
        {
            string path = configPath ?? DefaultConfigPath;

            if (!File.Exists(path))
            {
                try
                {
                    var defaultConfig = new ServerConfig();
                    defaultConfig.Save(path);
                    return defaultConfig;
                }
                catch (Exception ex)
                {
                    throw new IOException($"Varsayılan yapılandırma dosyası oluşturulamadı ({path}): {ex.Message}", ex);
                }
            }

            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException($"Yapılandırma dosyasına erişim izni yok ({path}): {ex.Message}", ex);
            }
            catch (IOException ex)
            {
                throw new IOException($"Yapılandırma dosyası okunamadı ({path}): {ex.Message}", ex);
            }
            catch (Exception ex)
            {
                throw new IOException($"Yapılandırma dosyası okunurken beklenmeyen hata oluştu ({path}): {ex.Message}", ex);
            }

            ServerConfig config;
            try
            {
                config = JsonSerializer.Deserialize<ServerConfig>(json, JsonOptions)
                    ?? throw new InvalidDataException($"Yapılandırma dosyası boş veya geçersiz ({path}).");
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException(
                    $"JSON yapılandırma dosyasında sözdizimi hatası var ({path}): {ex.Message}", ex);
            }
            catch (InvalidDataException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw new InvalidDataException(
                    $"Yapılandırma dosyası çözümlenemedi ({path}): {ex.Message}", ex);
            }

            // Validate fields read from JSON
            _ = config.ResolveBindIpAddress();

            if (config.Port < 1 || config.Port > 65535)
                throw new ArgumentOutOfRangeException(
                    nameof(config.Port),
                    $"JSON dosyasındaki Port değeri ({config.Port}) geçersiz. 1 ile 65535 arasında olmalıdır.");

            if (config.MaxClients < 1)
                throw new ArgumentOutOfRangeException(
                    nameof(config.MaxClients),
                    $"JSON dosyasındaki MaxClients değeri ({config.MaxClients}) geçersiz. En az 1 olmalıdır.");

            config.DefaultRooms = config.GetNormalizedRooms();
            return config;
        }

        public void Save(string? configPath = null)
        {
            string path = configPath ?? DefaultConfigPath;
            try
            {
                string? directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                string json = JsonSerializer.Serialize(this, JsonOptions);
                File.WriteAllText(path, json);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException($"Yapılandırma dosyasına yazma izni yok ({path}): {ex.Message}", ex);
            }
            catch (DirectoryNotFoundException ex)
            {
                throw new IOException($"Yapılandırma klasörü bulunamadı ({path}): {ex.Message}", ex);
            }
            catch (IOException ex)
            {
                throw new IOException($"Yapılandırma dosyası kaydedilemedi ({path}): {ex.Message}", ex);
            }
            catch (Exception ex)
            {
                throw new IOException($"Yapılandırma dosyası kaydedilirken beklenmeyen hata oluştu ({path}): {ex.Message}", ex);
            }
        }
    }
}

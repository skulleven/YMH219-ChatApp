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
        public bool AutoStart { get; set; } = true;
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

            return IPAddress.Any;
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
                var defaultConfig = new ServerConfig();
                defaultConfig.Save(path);
                return defaultConfig;
            }

            try
            {
                string json = File.ReadAllText(path);
                ServerConfig? config = JsonSerializer.Deserialize<ServerConfig>(json, JsonOptions);
                if (config is null)
                    return new ServerConfig();

                if (config.Port < 1 || config.Port > 65535)
                    config.Port = 5000;

                if (config.MaxClients < 1)
                    config.MaxClients = 50;

                config.DefaultRooms = config.GetNormalizedRooms();
                return config;
            }
            catch
            {
                return new ServerConfig();
            }
        }

        public void Save(string? configPath = null)
        {
            string path = configPath ?? DefaultConfigPath;
            string json = JsonSerializer.Serialize(this, JsonOptions);
            File.WriteAllText(path, json);
        }
    }
}

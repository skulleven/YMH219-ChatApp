using System.Text;
using ChatCore;

namespace ChatServerApp
{
    internal static class Program
    {
        private static readonly object ConsoleLock = new();

        private static async Task<int> Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
                Console.InputEncoding = Encoding.UTF8;
            }
            catch (Exception ex)
            {
                WriteLineSafe($"[UYARI] Konsol UTF-8 kodlaması ayarlanamadı: {ex.Message}");
            }

            string configPath = args.Length > 0 ? args[0] : ServerConfig.DefaultConfigPath;
            ServerConfig config;

            try
            {
                config = ServerConfig.LoadOrCreate(configPath);
            }
            catch (Exception ex)
            {
                WriteLineSafe($"[HATA] Yapılandırma yüklenemedi ({configPath}): {ex.Message}");
                return 1;
            }

            var history = new ChatHistoryService();
            history.ErrorOccurred += err => WriteLineSafe($"[UYARI] {err}");

            if (config.SaveLogsToFile && !string.IsNullOrWhiteSpace(config.LogFilePath))
            {
                try
                {
                    string logPath = Path.IsPathRooted(config.LogFilePath)
                        ? config.LogFilePath
                        : Path.Combine(AppContext.BaseDirectory, config.LogFilePath);
                    history.EnableAutoSave(logPath, $"TCP Sohbet Sunucusu (Port {config.Port})");
                }
                catch (Exception ex)
                {
                    WriteLineSafe($"[UYARI] Otomatik günlük dosyası açılamadı: {ex.Message}");
                }
            }

            using var server = new ChatServer();
            using var shutdownCts = new CancellationTokenSource();

            server.LogReceived += line =>
            {
                history.AddEntry(line);
                WriteLineSafe(line);
            };

            Console.CancelKeyPress += (_, e) =>
            {
                e.Cancel = true;
                shutdownCts.Cancel();
            };

            var localIps = ChatServer.GetLocalIPv4Addresses(err => WriteLineSafe($"[UYARI] {err}"));

            WriteLineSafe("============================================================");
            WriteLineSafe("  TCP/IP Sohbet Sunucusu (Console)");
            WriteLineSafe($"  Ayar Dosyası : {Path.GetFileName(configPath)}");
            WriteLineSafe($"  Bind / Port  : {config.BindAddress}:{config.Port}");
            WriteLineSafe($"  Odalar       : {string.Join(", ", config.GetNormalizedRooms())}");
            WriteLineSafe($"  Maks İstemci : {config.MaxClients}");
            WriteLineSafe($"  Yerel IP     : {string.Join(", ", localIps)}");
            WriteLineSafe("============================================================");
            WriteLineSafe("Komutlar: clients | say <mesaj> | kick <kullanici> | save [dosya] | help | exit");
            WriteLineSafe("");

            try
            {
                await server.StartAsync(config);
            }
            catch (Exception ex)
            {
                WriteLineSafe($"[HATA] Sunucu başlatılamadı: {ex.Message}");
                return 1;
            }

            Task inputTask = Task.Run(() => RunCommandLoopAsync(server, history, config, shutdownCts));

            try
            {
                await Task.Delay(Timeout.Infinite, shutdownCts.Token);
            }
            catch (OperationCanceledException)
            {
                // Kullanıcı veya Ctrl+C ile güvenli kapatma tetiklendi.
            }

            try
            {
                await server.StopAsync();
            }
            catch (Exception ex)
            {
                WriteLineSafe($"[HATA] Sunucu durdurulurken hata oluştu: {ex.Message}");
            }

            await Task.WhenAny(inputTask, Task.Delay(500));
            return 0;
        }

        private static async Task RunCommandLoopAsync(
            ChatServer server,
            ChatHistoryService history,
            ServerConfig config,
            CancellationTokenSource shutdownCts)
        {
            while (!shutdownCts.IsCancellationRequested)
            {
                string? input;
                try
                {
                    input = await Console.In.ReadLineAsync(shutdownCts.Token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (IOException ex)
                {
                    WriteLineSafe($"[HATA] Konsol girişi okunamadı: {ex.Message}");
                    break;
                }
                catch (Exception ex)
                {
                    WriteLineSafe($"[HATA] Komut satırı okunurken beklenmeyen hata oluştu: {ex.Message}");
                    break;
                }

                if (input is null)
                    break;

                string trimmed = input.Trim();
                if (string.IsNullOrWhiteSpace(trimmed))
                    continue;

                string[] parts = trimmed.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                string cmd = parts[0].ToLowerInvariant();
                string arg = parts.Length > 1 ? parts[1].Trim() : string.Empty;

                try
                {
                    switch (cmd)
                    {
                        case "clients":
                        case "list":
                            PrintClientsTable(server.GetConnectedClients());
                            break;

                        case "say":
                            if (string.IsNullOrWhiteSpace(arg))
                                WriteLineSafe("Kullanım: say <duyuru mesajı>");
                            else
                                await server.BroadcastAnnouncementAsync(arg);
                            break;

                        case "kick":
                            if (string.IsNullOrWhiteSpace(arg))
                                WriteLineSafe("Kullanım: kick <kullanıcı_adı>");
                            else
                                await server.KickClientAsync(arg);
                            break;

                        case "save":
                            string filePath = string.IsNullOrWhiteSpace(arg)
                                ? Path.Combine(AppContext.BaseDirectory, $"sunucu-gunlugu-{DateTime.Now:yyyyMMdd-HHmmss}.txt")
                                : arg;
                            await history.ExportToFileAsync(filePath, $"TCP Sohbet Sunucusu Günlüğü ({config.BindAddress}:{config.Port})");
                            WriteLineSafe($"Günlük kaydedildi: {filePath}");
                            break;

                        case "help":
                            WriteLineSafe("Komutlar:");
                            WriteLineSafe("  clients            - Bağlı istemcileri tablo halinde listeler");
                            WriteLineSafe("  say <mesaj>        - Tüm istemcilere sunucu duyurusu gönderir");
                            WriteLineSafe("  kick <kullanici>   - Belirtilen istemcinin bağlantısını keser");
                            WriteLineSafe("  save [dosya_yolu]  - Sunucu günlüğünü dosyaya kaydeder");
                            WriteLineSafe("  exit / quit        - Sunucuyu güvenli şekilde kapatır");
                            break;

                        case "exit":
                        case "quit":
                            shutdownCts.Cancel();
                            return;

                        default:
                            WriteLineSafe($"Bilinmeyen komut: '{cmd}'. Yardım için 'help' yazın.");
                            break;
                    }
                }
                catch (Exception ex)
                {
                    WriteLineSafe($"[HATA] '{cmd}' komutu çalıştırılırken hata oluştu: {ex.Message}");
                }
            }
        }

        public static void PrintClientsTable(IReadOnlyList<ClientInfo> clients)
        {
            lock (ConsoleLock)
            {
                Console.WriteLine();
                Console.WriteLine($"Bağlı İstemciler ({clients.Count}):");
                Console.WriteLine($"{"Kullanıcı Adı",-18} {"IP Adresi",-16} {"Port",-8} {"Oda",-14} {"Bağlanma Zamanı",-15}");
                Console.WriteLine(new string('-', 75));

                if (clients.Count == 0)
                {
                    Console.WriteLine("(Bağlı istemci yok)");
                }
                else
                {
                    foreach (ClientInfo c in clients)
                    {
                        Console.WriteLine($"{c.Username,-18} {c.IpAddress,-16} {c.Port,-8} {c.Room,-14} {c.ConnectedAtDisplay,-15}");
                    }
                }

                Console.WriteLine();
            }
        }

        private static void WriteLineSafe(string text)
        {
            lock (ConsoleLock)
            {
                Console.WriteLine(text);
            }
        }
    }
}

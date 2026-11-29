using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using ChatCore;

namespace ChatServerApp
{
    public sealed class ChatServer : IDisposable
    {
        private sealed class ConnectedClient : IDisposable
        {
            public ClientInfo Info { get; }
            public TcpClient TcpClient { get; }
            public StreamReader Reader { get; }
            public StreamWriter Writer { get; }
            public SemaphoreSlim WriteLock { get; } = new(1, 1);

            public ConnectedClient(ClientInfo info, TcpClient tcpClient, StreamReader reader, StreamWriter writer)
            {
                Info = info;
                TcpClient = tcpClient;
                Reader = reader;
                Writer = writer;
            }

            public async Task SendAsync(ChatMessage message, CancellationToken cancellationToken = default)
            {
                string payload = message.Serialize();
                await WriteLock.WaitAsync(cancellationToken).ConfigureAwait(false);
                try
                {
                    await Writer.WriteLineAsync(payload.AsMemory(), cancellationToken).ConfigureAwait(false);
                    await Writer.FlushAsync(cancellationToken).ConfigureAwait(false);
                }
                finally
                {
                    WriteLock.Release();
                }
            }

            public void Dispose()
            {
                try { Writer.Dispose(); } catch (Exception) { }
                try { Reader.Dispose(); } catch (Exception) { }
                try { TcpClient.Close(); } catch (Exception) { }
                try { TcpClient.Dispose(); } catch (Exception) { }
                try { WriteLock.Dispose(); } catch (Exception) { }
            }
        }

        private readonly ConcurrentDictionary<string, ConnectedClient> _clients = new(StringComparer.OrdinalIgnoreCase);
        private TcpListener? _listener;
        private CancellationTokenSource? _cts;
        private Task? _acceptLoopTask;
        private ServerConfig _activeConfig = new();

        public bool IsRunning { get; private set; }
        public int Port => _activeConfig.Port;
        public string BindAddress => _activeConfig.BindAddress;

        public event Action<string>? LogReceived;
        public event Action<IReadOnlyList<ClientInfo>>? ClientsChanged;
        public event Action<bool>? RunningStateChanged;

        public IReadOnlyList<ClientInfo> GetConnectedClients()
        {
            return _clients.Values
                .Select(c => c.Info)
                .OrderBy(c => c.ConnectedAt)
                .ToList();
        }

        public static List<string> GetLocalIPv4Addresses(Action<string>? onError = null)
        {
            var addresses = new List<string> { "127.0.0.1" };
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Loopback)
                        continue;

                    foreach (UnicastIPAddressInformation ip in ni.GetIPProperties().UnicastAddresses)
                    {
                        if (ip.Address.AddressFamily == AddressFamily.InterNetwork)
                        {
                            string ipStr = ip.Address.ToString();
                            if (!addresses.Contains(ipStr))
                                addresses.Add(ipStr);
                        }
                    }
                }
            }
            catch (NetworkInformationException ex)
            {
                onError?.Invoke($"Yerel ağ arayüzleri okunamadı, yalnızca 127.0.0.1 kullanılacak: {ex.Message}");
            }
            catch (Exception ex)
            {
                onError?.Invoke($"Yerel IP adresleri tespit edilirken hata oluştu: {ex.Message}");
            }

            return addresses;
        }

        public Task StartAsync(ServerConfig config)
        {
            if (IsRunning)
                throw new InvalidOperationException("Sunucu zaten çalışıyor.");

            if (config.Port < 1 || config.Port > 65535)
                throw new ArgumentOutOfRangeException(nameof(config), $"Port numarası ({config.Port}) 1 ile 65535 arasında olmalıdır.");

            _activeConfig = config;
            IPAddress bindIp = config.ResolveBindIpAddress();

            _cts = new CancellationTokenSource();
            _listener = new TcpListener(bindIp, config.Port);

            try
            {
                _listener.Start();
            }
            catch (SocketException ex)
            {
                _cts.Dispose();
                _cts = null;
                _listener = null;

                string reason = ex.SocketErrorCode switch
                {
                    SocketError.AddressAlreadyInUse => $"Port {config.Port} başka bir uygulama tarafından kullanılıyor.",
                    SocketError.AccessDenied => $"Port {config.Port} dinleme izni reddedildi (farklı bir port seçin veya yönetici olarak çalıştırın).",
                    SocketError.AddressNotAvailable => $"Belirtilen BindAddress ({config.BindAddress}) bu bilgisayarda geçerli değil.",
                    _ => $"Port {config.Port} dinlenemedi ({ex.SocketErrorCode}): {ex.Message}"
                };

                throw new InvalidOperationException(reason, ex);
            }
            catch (Exception ex)
            {
                _cts.Dispose();
                _cts = null;
                _listener = null;
                throw new InvalidOperationException($"Sunucu başlatılırken beklenmeyen hata oluştu: {ex.Message}", ex);
            }

            IsRunning = true;
            RunningStateChanged?.Invoke(true);
            var localIps = GetLocalIPv4Addresses(err => Log($"[UYARI] {err}"));
            Log($"Sunucu başlatıldı ({config.BindAddress}:{config.Port}). Maksimum istemci: {config.MaxClients}. Yerel IP: {string.Join(", ", localIps)}");

            _acceptLoopTask = Task.Run(() => AcceptClientsLoopAsync(_cts.Token));
            return Task.CompletedTask;
        }

        public async Task StopAsync()
        {
            if (!IsRunning)
                return;

            IsRunning = false;
            Log("Sunucu durduruluyor...");

            try
            {
                await BroadcastAsync(new ChatMessage
                {
                    Type = MessageType.System,
                    Sender = "Sunucu",
                    Content = "Sunucu kapatıldı. Bağlantınız sonlandırılıyor.",
                    Timestamp = DateTime.Now
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log($"[UYARI] İstemcilere kapanış bildirimi gönderilirken hata oluştu: {ex.Message}");
            }

            try
            {
                _cts?.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // CancellationTokenSource zaten serbest bırakılmış.
            }
            catch (Exception ex)
            {
                Log($"[UYARI] İptal sinyali gönderilirken hata oluştu: {ex.Message}");
            }

            try
            {
                _listener?.Stop();
            }
            catch (SocketException ex)
            {
                Log($"[UYARI] TCP dinleyici durdurulurken soket hatası oluştu: {ex.Message}");
            }
            catch (Exception ex)
            {
                Log($"[UYARI] TCP dinleyici durdurulurken hata oluştu: {ex.Message}");
            }

            foreach (var kvp in _clients.ToArray())
            {
                if (_clients.TryRemove(kvp.Key, out var client))
                {
                    client.Dispose();
                }
            }

            if (_acceptLoopTask is not null)
            {
                try
                {
                    await Task.WhenAny(_acceptLoopTask, Task.Delay(1500)).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Kapanış sırasında normal iptal.
                }
                catch (Exception ex)
                {
                    Log($"[UYARI] Dinleme döngüsü kapatılırken hata oluştu: {ex.Message}");
                }
            }

            _cts?.Dispose();
            _cts = null;
            _listener = null;
            _acceptLoopTask = null;

            NotifyClientsChanged();
            RunningStateChanged?.Invoke(false);
            Log("Sunucu durduruldu.");
        }

        public async Task BroadcastAnnouncementAsync(string text)
        {
            if (!IsRunning)
                throw new InvalidOperationException("Sunucu çalışmadığı için duyuru gönderilemez.");

            if (string.IsNullOrWhiteSpace(text))
                return;

            try
            {
                var msg = new ChatMessage
                {
                    Type = MessageType.System,
                    Sender = "Sunucu",
                    Content = $"[DUYURU] {text.Trim()}",
                    Timestamp = DateTime.Now
                };

                await BroadcastAsync(msg).ConfigureAwait(false);
                Log($"Duyuru gönderildi: {text.Trim()}");
            }
            catch (Exception ex)
            {
                Log($"[HATA] Duyuru gönderilirken hata oluştu: {ex.Message}");
                throw;
            }
        }

        public async Task KickClientAsync(string username)
        {
            if (string.IsNullOrWhiteSpace(username))
                return;

            if (!_clients.TryGetValue(username.Trim(), out var client))
            {
                Log($"[UYARI] Çıkarılmak istenen '{username}' kullanıcısı bağlı değil.");
                return;
            }

            try
            {
                await client.SendAsync(new ChatMessage
                {
                    Type = MessageType.Error,
                    Sender = "Sunucu",
                    Content = "Sunucu tarafından bağlantınız sonlandırıldı.",
                    Timestamp = DateTime.Now
                }).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log($"[UYARI] '{client.Info.Username}' istemcisine çıkış bildirimi gönderilemedi: {ex.Message}");
            }

            client.Dispose();
            Log($"İstemci çıkarıldı: {client.Info.Username}");
        }

        private async Task AcceptClientsLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested && _listener is not null)
            {
                try
                {
                    TcpClient tcpClient = await _listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
                    _ = Task.Run(() => HandleClientAsync(tcpClient, cancellationToken), CancellationToken.None);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException ex) when (cancellationToken.IsCancellationRequested)
                {
                    Log($"Dinleyici kapatıldı ({ex.SocketErrorCode}).");
                    break;
                }
                catch (SocketException ex)
                {
                    Log($"[HATA] Yeni istemci kabul edilirken soket hatası ({ex.SocketErrorCode}): {ex.Message}");
                }
                catch (Exception ex)
                {
                    Log($"[HATA] İstemci kabul hatası: {ex.Message}");
                }
            }
        }

        private async Task HandleClientAsync(TcpClient tcpClient, CancellationToken serverToken)
        {
            ConnectedClient? connectedClient = null;
            string remoteIp = "Bilinmiyor";
            int remotePort = 0;

            try
            {
                if (tcpClient.Client.RemoteEndPoint is IPEndPoint endPoint)
                {
                    remoteIp = endPoint.Address.MapToIPv4().ToString();
                    remotePort = endPoint.Port;
                }
            }
            catch (Exception ex)
            {
                Log($"[UYARI] İstemci uç nokta bilgisi alınamadı: {ex.Message}");
            }

            try
            {
                NetworkStream stream = tcpClient.GetStream();
                var reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
                var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

                if (_clients.Count >= _activeConfig.MaxClients)
                {
                    await SendRawErrorAsync(writer, $"Sunucu dolu (maksimum {_activeConfig.MaxClients} istemci).").ConfigureAwait(false);
                    tcpClient.Close();
                    Log($"[UYARI] Bağlantı reddedildi ({remoteIp}:{remotePort}): Sunucu kapasitesi dolu ({_activeConfig.MaxClients}).");
                    return;
                }

                using var handshakeCts = CancellationTokenSource.CreateLinkedTokenSource(serverToken);
                handshakeCts.CancelAfter(TimeSpan.FromSeconds(10));

                string? joinLine = await reader.ReadLineAsync(handshakeCts.Token).ConfigureAwait(false);
                if (!ChatMessage.TryDeserialize(joinLine, out ChatMessage? joinMsg, out string? parseError) ||
                    joinMsg is null || joinMsg.Type != MessageType.Join || string.IsNullOrWhiteSpace(joinMsg.Sender))
                {
                    await SendRawErrorAsync(writer, "Geçersiz bağlantı isteği. Geçerli bir kullanıcı adı girin.").ConfigureAwait(false);
                    tcpClient.Close();
                    Log($"[UYARI] Geçersiz el sıkışma isteği ({remoteIp}:{remotePort}): {parseError ?? "Eksik kullanıcı adı"}");
                    return;
                }

                string username = joinMsg.Sender.Trim();
                if (username.Length > 24 || username.Contains(' '))
                {
                    await SendRawErrorAsync(writer, "Kullanıcı adı boşluk içermemeli ve en fazla 24 karakter olmalıdır.").ConfigureAwait(false);
                    tcpClient.Close();
                    return;
                }

                string fallbackRoom = _activeConfig.GetNormalizedRooms()[0];
                string room = ChatMessage.NormalizeRoomName(joinMsg.Room, fallbackRoom);

                var info = new ClientInfo
                {
                    Username = username,
                    IpAddress = remoteIp,
                    Port = remotePort,
                    Room = room,
                    ConnectedAt = DateTime.Now
                };

                var candidate = new ConnectedClient(info, tcpClient, reader, writer);
                if (!_clients.TryAdd(username, candidate))
                {
                    await SendRawErrorAsync(writer, $"'{username}' kullanıcı adı zaten kullanımda.").ConfigureAwait(false);
                    candidate.Dispose();
                    Log($"[UYARI] Aynı kullanıcı adı reddedildi: {username} ({remoteIp}:{remotePort})");
                    return;
                }

                connectedClient = candidate;
                Log($"Bağlandı: {username} ({info.EndPointDisplay}) -> Oda: {room}");
                NotifyClientsChanged();

                await connectedClient.SendAsync(new ChatMessage
                {
                    Type = MessageType.System,
                    Sender = "Sunucu",
                    Room = room,
                    Content = $"Sunucuya hoş geldiniz, {username}! Aktif oda: {room}",
                    Timestamp = DateTime.Now
                }, serverToken).ConfigureAwait(false);

                await BroadcastToRoomAsync(room, new ChatMessage
                {
                    Type = MessageType.System,
                    Sender = "Sunucu",
                    Room = room,
                    Content = $"{username} ({room}) odasına katıldı.",
                    Timestamp = DateTime.Now
                }, excludeUsername: username).ConfigureAwait(false);

                await BroadcastUserListAsync().ConfigureAwait(false);

                while (!serverToken.IsCancellationRequested)
                {
                    string? line = await reader.ReadLineAsync(serverToken).ConfigureAwait(false);
                    if (line is null)
                        break;

                    if (!ChatMessage.TryDeserialize(line, out ChatMessage? message, out string? msgError) || message is null)
                    {
                        Log($"[UYARI] {connectedClient.Info.Username} istemcisinden bozuk mesaj alındı: {msgError}");
                        continue;
                    }

                    message.Sender = connectedClient.Info.Username;
                    message.Timestamp = DateTime.Now;

                    if (message.Type == MessageType.Leave)
                        break;

                    await ProcessClientMessageAsync(connectedClient, message).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (!serverToken.IsCancellationRequested)
            {
                Log($"[UYARI] Bağlantı el sıkışma zaman aşımına uğradı ({remoteIp}:{remotePort}).");
            }
            catch (OperationCanceledException)
            {
                // Sunucu kapanışı nedeniyle iptal edildi.
            }
            catch (IOException ex)
            {
                string label = connectedClient?.Info.Username ?? $"{remoteIp}:{remotePort}";
                Log($"[UYARI] İstemci bağlantısı beklenmedik şekilde koptu ({label}): {ex.Message}");
            }
            catch (SocketException ex)
            {
                string label = connectedClient?.Info.Username ?? $"{remoteIp}:{remotePort}";
                Log($"[UYARI] İstemci soket hatası ({label}, {ex.SocketErrorCode}): {ex.Message}");
            }
            catch (ObjectDisposedException)
            {
                // İstemci çıkarıldığı veya sunucu kapatıldığı için soket kapatıldı.
            }
            catch (Exception ex)
            {
                string label = connectedClient?.Info.Username ?? $"{remoteIp}:{remotePort}";
                Log($"[HATA] İstemci işlenirken beklenmeyen hata ({label}): {ex.Message}");
            }
            finally
            {
                if (connectedClient is not null)
                {
                    string username = connectedClient.Info.Username;
                    string room = connectedClient.Info.Room;
                    bool removed = _clients.TryRemove(username, out _);
                    connectedClient.Dispose();

                    if (removed)
                    {
                        Log($"Ayrıldı: {username} ({connectedClient.Info.EndPointDisplay})");
                        NotifyClientsChanged();

                        if (IsRunning)
                        {
                            try
                            {
                                await BroadcastToRoomAsync(room, new ChatMessage
                                {
                                    Type = MessageType.System,
                                    Sender = "Sunucu",
                                    Room = room,
                                    Content = $"{username} sohbetten ayrıldı.",
                                    Timestamp = DateTime.Now
                                }).ConfigureAwait(false);

                                await BroadcastUserListAsync().ConfigureAwait(false);
                            }
                            catch (Exception ex)
                            {
                                Log($"[UYARI] Ayrılma bildirimi yayınlanırken hata oluştu ({username}): {ex.Message}");
                            }
                        }
                    }
                }
                else
                {
                    try { tcpClient.Dispose(); } catch (Exception) { }
                }
            }
        }

        private async Task ProcessClientMessageAsync(ConnectedClient senderClient, ChatMessage message)
        {
            try
            {
                switch (message.Type)
                {
                    case MessageType.RoomMessage:
                    {
                        if (string.IsNullOrWhiteSpace(message.Content))
                            return;

                        message.Room = senderClient.Info.Room;
                        message.Content = message.Content.Trim();
                        Log($"[{message.Room}] {senderClient.Info.Username}: {message.Content}");
                        await BroadcastToRoomAsync(message.Room, message).ConfigureAwait(false);
                        break;
                    }

                    case MessageType.PrivateMessage:
                    {
                        string targetName = message.Recipient?.Trim() ?? string.Empty;
                        string content = message.Content?.Trim() ?? string.Empty;

                        if (string.IsNullOrWhiteSpace(targetName) || string.IsNullOrWhiteSpace(content))
                            return;

                        if (string.Equals(targetName, senderClient.Info.Username, StringComparison.OrdinalIgnoreCase))
                        {
                            await SafeSendAsync(senderClient, new ChatMessage
                            {
                                Type = MessageType.Error,
                                Sender = "Sunucu",
                                Content = "Kendinize özel mesaj gönderemezsiniz.",
                                Timestamp = DateTime.Now
                            }).ConfigureAwait(false);
                            return;
                        }

                        if (!_clients.TryGetValue(targetName, out var targetClient))
                        {
                            await SafeSendAsync(senderClient, new ChatMessage
                            {
                                Type = MessageType.Error,
                                Sender = "Sunucu",
                                Content = $"'{targetName}' kullanıcısı çevrimiçi değil.",
                                Timestamp = DateTime.Now
                            }).ConfigureAwait(false);
                            return;
                        }

                        var pm = new ChatMessage
                        {
                            Type = MessageType.PrivateMessage,
                            Sender = senderClient.Info.Username,
                            Recipient = targetClient.Info.Username,
                            Room = senderClient.Info.Room,
                            Content = content,
                            Timestamp = DateTime.Now
                        };

                        await SafeSendAsync(targetClient, pm).ConfigureAwait(false);
                        await SafeSendAsync(senderClient, pm).ConfigureAwait(false);
                        Log($"[ÖZEL] {pm.Sender} -> {pm.Recipient}: {pm.Content}");
                        break;
                    }

                    case MessageType.ChangeRoom:
                    {
                        string fallbackRoom = _activeConfig.GetNormalizedRooms()[0];
                        string newRoom = ChatMessage.NormalizeRoomName(message.Room, fallbackRoom);
                        string oldRoom = senderClient.Info.Room;

                        if (string.Equals(oldRoom, newRoom, StringComparison.OrdinalIgnoreCase))
                            return;

                        senderClient.Info.Room = newRoom;
                        Log($"Oda değişikliği: {senderClient.Info.Username} ({oldRoom} -> {newRoom})");
                        NotifyClientsChanged();

                        await BroadcastToRoomAsync(oldRoom, new ChatMessage
                        {
                            Type = MessageType.System,
                            Sender = "Sunucu",
                            Room = oldRoom,
                            Content = $"{senderClient.Info.Username} {oldRoom} odasından ayrıldı.",
                            Timestamp = DateTime.Now
                        }).ConfigureAwait(false);

                        await SafeSendAsync(senderClient, new ChatMessage
                        {
                            Type = MessageType.System,
                            Sender = "Sunucu",
                            Room = newRoom,
                            Content = $"{newRoom} odasına katıldınız.",
                            Timestamp = DateTime.Now
                        }).ConfigureAwait(false);

                        await BroadcastToRoomAsync(newRoom, new ChatMessage
                        {
                            Type = MessageType.System,
                            Sender = "Sunucu",
                            Room = newRoom,
                            Content = $"{senderClient.Info.Username} {newRoom} odasına katıldı.",
                            Timestamp = DateTime.Now
                        }, excludeUsername: senderClient.Info.Username).ConfigureAwait(false);

                        await BroadcastUserListAsync().ConfigureAwait(false);
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"[HATA] Mesaj işlenirken hata oluştu ({senderClient.Info.Username}): {ex.Message}");
                await SafeSendAsync(senderClient, new ChatMessage
                {
                    Type = MessageType.Error,
                    Sender = "Sunucu",
                    Content = $"Mesajınız işlenirken sunucu hatası oluştu: {ex.Message}",
                    Timestamp = DateTime.Now
                }).ConfigureAwait(false);
            }
        }

        private async Task BroadcastToRoomAsync(string room, ChatMessage message, string? excludeUsername = null)
        {
            var targets = _clients.Values
                .Where(c => string.Equals(c.Info.Room, room, StringComparison.OrdinalIgnoreCase) &&
                            (excludeUsername is null || !string.Equals(c.Info.Username, excludeUsername, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            await Task.WhenAll(targets.Select(t => SafeSendAsync(t, message))).ConfigureAwait(false);
        }

        private async Task BroadcastAsync(ChatMessage message)
        {
            var targets = _clients.Values.ToList();
            await Task.WhenAll(targets.Select(t => SafeSendAsync(t, message))).ConfigureAwait(false);
        }

        private async Task BroadcastUserListAsync()
        {
            var allUsers = _clients.Values
                .OrderBy(c => c.Info.Username, StringComparer.OrdinalIgnoreCase)
                .Select(c => $"{c.Info.Username} ({c.Info.Room})")
                .ToList();

            var rooms = _activeConfig.GetNormalizedRooms()
                .Concat(_clients.Values.Select(c => c.Info.Room))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var listMsg = new ChatMessage
            {
                Type = MessageType.UserList,
                Sender = "Sunucu",
                Users = allUsers,
                Rooms = rooms,
                Timestamp = DateTime.Now
            };

            await BroadcastAsync(listMsg).ConfigureAwait(false);
        }

        private async Task SafeSendAsync(ConnectedClient client, ChatMessage message)
        {
            try
            {
                await client.SendAsync(message).ConfigureAwait(false);
            }
            catch (ObjectDisposedException)
            {
                // İstemci soketi kapatılmış.
            }
            catch (Exception ex)
            {
                Log($"[UYARI] '{client.Info.Username}' istemcisine mesaj gönderilemedi: {ex.Message}");
            }
        }

        private async Task SendRawErrorAsync(StreamWriter writer, string errorText)
        {
            try
            {
                var err = new ChatMessage
                {
                    Type = MessageType.Error,
                    Sender = "Sunucu",
                    Content = errorText,
                    Timestamp = DateTime.Now
                };
                await writer.WriteLineAsync(err.Serialize()).ConfigureAwait(false);
                await writer.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                Log($"[UYARI] İstemciye hata paketi gönderilemedi: {ex.Message}");
            }
        }

        private void NotifyClientsChanged()
        {
            ClientsChanged?.Invoke(GetConnectedClients());
        }

        private void Log(string text)
        {
            LogReceived?.Invoke($"[{DateTime.Now:HH:mm:ss}] {text}");
        }

        public void Dispose()
        {
            try { _cts?.Cancel(); } catch (Exception) { }
            try { _listener?.Stop(); } catch (Exception) { }
            foreach (var kvp in _clients.ToArray())
            {
                if (_clients.TryRemove(kvp.Key, out var client))
                {
                    client.Dispose();
                }
            }
            try { _cts?.Dispose(); } catch (Exception) { }
        }
    }
}

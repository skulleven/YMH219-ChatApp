using System.Net.Sockets;
using System.Text;
using ChatCore;

namespace ChatApp.Networking
{
    public sealed class ChatClientService : IDisposable
    {
        private readonly SemaphoreSlim _writeLock = new(1, 1);
        private TcpClient? _tcpClient;
        private StreamReader? _reader;
        private StreamWriter? _writer;
        private CancellationTokenSource? _cts;
        private Task? _receiveTask;
        private int _disconnectSignaled;

        public bool IsConnected { get; private set; }
        public string Username { get; private set; } = string.Empty;
        public string CurrentRoom { get; private set; } = "#genel";
        public string Host { get; private set; } = string.Empty;
        public int Port { get; private set; }

        public event Action<ChatMessage>? MessageReceived;
        public event Action<bool, string>? ConnectionStateChanged;
        public event Action<string>? ErrorOccurred;

        public async Task ConnectAsync(string host, int port, string username, string room, TimeSpan? timeout = null)
        {
            if (IsConnected)
                throw new InvalidOperationException("Zaten bir sunucuya bağlısınız.");

            host = (host ?? string.Empty).Trim();
            username = (username ?? string.Empty).Trim();
            string normalizedRoom = ChatMessage.NormalizeRoomName(room);

            if (string.IsNullOrWhiteSpace(host))
                throw new ArgumentException("Sunucu IP adresi boş olamaz.", nameof(host));

            if (port < 1 || port > 65535)
                throw new ArgumentOutOfRangeException(nameof(port), "Port numarası 1 ile 65535 arasında olmalıdır.");

            if (string.IsNullOrWhiteSpace(username))
                throw new ArgumentException("Kullanıcı adı boş olamaz.", nameof(username));

            if (username.Contains(' ') || username.Length > 24)
                throw new ArgumentException("Kullanıcı adı boşluk içermemeli ve en fazla 24 karakter olmalıdır.", nameof(username));

            TimeSpan connectTimeout = timeout ?? TimeSpan.FromSeconds(5);
            var tcpClient = new TcpClient();

            try
            {
                using var connectCts = new CancellationTokenSource(connectTimeout);
                await tcpClient.ConnectAsync(host, port, connectCts.Token).ConfigureAwait(false);

                NetworkStream stream = tcpClient.GetStream();
                var reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
                var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

                var joinMsg = new ChatMessage
                {
                    Type = MessageType.Join,
                    Sender = username,
                    Room = normalizedRoom,
                    Timestamp = DateTime.Now
                };

                await writer.WriteLineAsync(joinMsg.Serialize()).ConfigureAwait(false);
                await writer.FlushAsync().ConfigureAwait(false);

                using var responseCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                string? firstLine = await reader.ReadLineAsync(responseCts.Token).ConfigureAwait(false);

                if (!ChatMessage.TryDeserialize(firstLine, out ChatMessage? firstMsg, out string? parseError) || firstMsg is null)
                    throw new IOException($"Sunucudan geçerli yanıt alınamadı: {parseError ?? "Bağlantı erken kapandı."}");

                if (firstMsg.Type == MessageType.Error)
                    throw new InvalidOperationException(firstMsg.Content);

                _tcpClient = tcpClient;
                _reader = reader;
                _writer = writer;
                _cts = new CancellationTokenSource();
                Interlocked.Exchange(ref _disconnectSignaled, 0);

                Host = host;
                Port = port;
                Username = username;
                CurrentRoom = string.IsNullOrWhiteSpace(firstMsg.Room) ? normalizedRoom : firstMsg.Room;
                IsConnected = true;

                ConnectionStateChanged?.Invoke(true, $"{host}:{port} ({CurrentRoom})");
                MessageReceived?.Invoke(firstMsg);

                _receiveTask = Task.Run(() => ReceiveLoopAsync(_cts.Token));
            }
            catch (OperationCanceledException)
            {
                CleanupSocketResources(tcpClient);
                throw new TimeoutException($"Sunucuya bağlanılamadı ({host}:{port}) - bağlantı zaman aşımına uğradı.");
            }
            catch (SocketException ex)
            {
                CleanupSocketResources(tcpClient);
                string message = ex.SocketErrorCode switch
                {
                    SocketError.ConnectionRefused => $"Bağlantı reddedildi ({host}:{port}). Sunucunun çalıştığından ve IP/Port bilgilerinin doğru olduğundan emin olun.",
                    SocketError.HostNotFound => $"Sunucu adresi bulunamadı ('{host}'). IP adresini veya ana bilgisayar adını kontrol edin.",
                    SocketError.NetworkUnreachable or SocketError.HostUnreachable => $"Ağ üzerinden sunucuya ({host}:{port}) ulaşılamıyor. Ağ bağlantınızı kontrol edin.",
                    SocketError.TimedOut => $"Sunucu ({host}:{port}) yanıt vermedi (bağlantı zaman aşımı).",
                    _ => $"Sunucuya bağlanılamadı ({host}:{port}, {ex.SocketErrorCode}): {ex.Message}"
                };
                throw new IOException(message, ex);
            }
            catch (IOException ex)
            {
                CleanupSocketResources(tcpClient);
                throw new IOException($"Sunucu ile iletişim kurulamadı ({host}:{port}): {ex.Message}", ex);
            }
            catch (InvalidOperationException)
            {
                CleanupSocketResources(tcpClient);
                throw;
            }
            catch (Exception ex)
            {
                CleanupSocketResources(tcpClient);
                throw new IOException($"Bağlantı sırasında beklenmeyen hata oluştu ({host}:{port}): {ex.Message}", ex);
            }
        }

        public async Task SendRoomMessageAsync(string content)
        {
            if (!IsConnected)
                throw new InvalidOperationException("Mesaj göndermek için önce sunucuya bağlanmalısınız.");

            if (string.IsNullOrWhiteSpace(content))
                return;

            await SendMessageAsync(new ChatMessage
            {
                Type = MessageType.RoomMessage,
                Sender = Username,
                Room = CurrentRoom,
                Content = content.Trim(),
                Timestamp = DateTime.Now
            }).ConfigureAwait(false);
        }

        public async Task SendPrivateMessageAsync(string recipient, string content)
        {
            if (!IsConnected)
                throw new InvalidOperationException("Özel mesaj göndermek için önce sunucuya bağlanmalısınız.");

            if (string.IsNullOrWhiteSpace(recipient) || string.IsNullOrWhiteSpace(content))
                return;

            await SendMessageAsync(new ChatMessage
            {
                Type = MessageType.PrivateMessage,
                Sender = Username,
                Recipient = recipient.Trim(),
                Room = CurrentRoom,
                Content = content.Trim(),
                Timestamp = DateTime.Now
            }).ConfigureAwait(false);
        }

        public async Task ChangeRoomAsync(string newRoom)
        {
            if (!IsConnected)
                throw new InvalidOperationException("Oda değiştirmek için önce sunucuya bağlanmalısınız.");

            string normalized = ChatMessage.NormalizeRoomName(newRoom);
            if (string.Equals(normalized, CurrentRoom, StringComparison.OrdinalIgnoreCase))
                return;

            await SendMessageAsync(new ChatMessage
            {
                Type = MessageType.ChangeRoom,
                Sender = Username,
                Room = normalized,
                Timestamp = DateTime.Now
            }).ConfigureAwait(false);
        }

        public async Task DisconnectAsync(string reason = "Bağlantı kesildi.")
        {
            if (!IsConnected && _tcpClient is null)
                return;

            bool shouldNotify = Interlocked.Exchange(ref _disconnectSignaled, 1) == 0;

            if (IsConnected && _writer is not null)
            {
                try
                {
                    await SendMessageAsync(new ChatMessage
                    {
                        Type = MessageType.Leave,
                        Sender = Username,
                        Room = CurrentRoom,
                        Timestamp = DateTime.Now
                    }).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    ErrorOccurred?.Invoke($"Çıkış bildirimi gönderilemedi: {ex.Message}");
                }
            }

            IsConnected = false;

            try { _cts?.Cancel(); } catch (ObjectDisposedException) { }
            DisposeConnectionResources();

            if (_receiveTask is not null && Task.CurrentId != _receiveTask.Id)
            {
                try
                {
                    await Task.WhenAny(_receiveTask, Task.Delay(1000)).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    // Bağlantı kapatılırken normal iptal.
                }
                catch (Exception ex)
                {
                    ErrorOccurred?.Invoke($"Dinleme görevi kapatılırken hata oluştu: {ex.Message}");
                }
            }

            _receiveTask = null;

            if (shouldNotify)
            {
                ConnectionStateChanged?.Invoke(false, reason);
            }
        }

        private async Task SendMessageAsync(ChatMessage message)
        {
            if (_writer is null || _cts is null)
                throw new InvalidOperationException("Sunucu bağlantısı aktif değil.");

            string payload = message.Serialize();
            await _writeLock.WaitAsync().ConfigureAwait(false);
            try
            {
                if (_writer is null)
                    throw new InvalidOperationException("Sunucu bağlantısı kapalı.");

                await _writer.WriteLineAsync(payload).ConfigureAwait(false);
                await _writer.FlushAsync().ConfigureAwait(false);
            }
            catch (IOException ex)
            {
                ErrorOccurred?.Invoke($"Mesaj gönderilemedi (ağ bağlantısı kesildi): {ex.Message}");
                _ = Task.Run(() => DisconnectAsync("Sunucu bağlantısı kesildi."));
            }
            catch (SocketException ex)
            {
                ErrorOccurred?.Invoke($"Mesaj gönderilemedi (soket hatası - {ex.SocketErrorCode}): {ex.Message}");
                _ = Task.Run(() => DisconnectAsync("Sunucu bağlantısı kesildi."));
            }
            catch (ObjectDisposedException)
            {
                ErrorOccurred?.Invoke("Mesaj gönderilemedi: Bağlantı kapatılmış.");
                _ = Task.Run(() => DisconnectAsync("Sunucu bağlantısı kapatıldı."));
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke($"Mesaj gönderilirken beklenmeyen hata oluştu: {ex.Message}");
            }
            finally
            {
                _writeLock.Release();
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
        {
            string disconnectReason = "Sunucu bağlantısı sonlandı.";
            try
            {
                while (!cancellationToken.IsCancellationRequested && _reader is not null)
                {
                    string? line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
                    if (line is null)
                        break;

                    if (!ChatMessage.TryDeserialize(line, out ChatMessage? message, out string? parseError) || message is null)
                    {
                        ErrorOccurred?.Invoke($"Sunucudan gelen mesaj okunamadı: {parseError}");
                        continue;
                    }

                    if (message.Type == MessageType.System && !string.IsNullOrWhiteSpace(message.Room))
                    {
                        CurrentRoom = message.Room;
                    }

                    MessageReceived?.Invoke(message);
                }
            }
            catch (OperationCanceledException)
            {
                disconnectReason = "Bağlantı kesildi.";
            }
            catch (IOException ex)
            {
                disconnectReason = $"Sunucu ile bağlantı koptu: {ex.Message}";
            }
            catch (SocketException ex)
            {
                disconnectReason = $"Ağ hatası ({ex.SocketErrorCode}): {ex.Message}";
            }
            catch (ObjectDisposedException)
            {
                disconnectReason = "Bağlantı kapatıldı.";
            }
            catch (Exception ex)
            {
                disconnectReason = $"Beklenmeyen bağlantı hatası: {ex.Message}";
                ErrorOccurred?.Invoke(disconnectReason);
            }
            finally
            {
                IsConnected = false;
                DisposeConnectionResources();

                if (Interlocked.Exchange(ref _disconnectSignaled, 1) == 0)
                {
                    ConnectionStateChanged?.Invoke(false, disconnectReason);
                }
            }
        }

        private void DisposeConnectionResources()
        {
            try { _writer?.Dispose(); } catch (Exception) { }
            try { _reader?.Dispose(); } catch (Exception) { }
            try { _tcpClient?.Close(); } catch (Exception) { }
            try { _tcpClient?.Dispose(); } catch (Exception) { }
            try { _cts?.Dispose(); } catch (Exception) { }

            _writer = null;
            _reader = null;
            _tcpClient = null;
            _cts = null;
        }

        private static void CleanupSocketResources(TcpClient tcpClient)
        {
            try { tcpClient.Close(); } catch (Exception) { }
            try { tcpClient.Dispose(); } catch (Exception) { }
        }

        public void Dispose()
        {
            IsConnected = false;
            try { _cts?.Cancel(); } catch (Exception) { }
            DisposeConnectionResources();
            try { _writeLock.Dispose(); } catch (Exception) { }
        }
    }
}

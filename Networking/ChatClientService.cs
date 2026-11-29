using System.Net.Sockets;
using System.Text;
using ChatApp.Models;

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
            string normalizedRoom = ChatServer.NormalizeRoomName(room);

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
                ChatMessage? firstMsg = ChatMessage.Deserialize(firstLine);

                if (firstMsg is null)
                {
                    throw new IOException("Sunucudan geçerli yanıt alınamadı.");
                }

                if (firstMsg.Type == MessageType.Error)
                {
                    throw new InvalidOperationException(firstMsg.Content);
                }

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

                ConnectionStateChanged?.Invoke(true, $"{host}:{port} sunucusuna bağlanıldı ({CurrentRoom})");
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
                throw new IOException($"Sunucuya ulaşılamadı ({host}:{port}): {ex.Message}", ex);
            }
            catch
            {
                CleanupSocketResources(tcpClient);
                throw;
            }
        }

        public async Task SendRoomMessageAsync(string content)
        {
            if (!IsConnected || string.IsNullOrWhiteSpace(content))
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
            if (!IsConnected || string.IsNullOrWhiteSpace(recipient) || string.IsNullOrWhiteSpace(content))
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
                return;

            string normalized = ChatServer.NormalizeRoomName(newRoom);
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

        public async Task DisconnectAsync(string reason = "Bağlantı kullanıcı tarafından kesildi.")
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
                catch
                {
                    // Ignore errors when notifying disconnect.
                }
            }

            IsConnected = false;

            try { _cts?.Cancel(); } catch { }
            DisposeConnectionResources();

            if (_receiveTask is not null && Task.CurrentId != _receiveTask.Id)
            {
                try
                {
                    await Task.WhenAny(_receiveTask, Task.Delay(1000)).ConfigureAwait(false);
                }
                catch
                {
                    // Ignore task cancellation.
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
                    return;

                await _writer.WriteLineAsync(payload).ConfigureAwait(false);
                await _writer.FlushAsync().ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
            {
                ErrorOccurred?.Invoke($"Mesaj gönderilemedi: {ex.Message}");
                _ = Task.Run(() => DisconnectAsync("Sunucu bağlantısı kesildi."));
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

                    ChatMessage? message = ChatMessage.Deserialize(line);
                    if (message is null)
                        continue;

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
            catch (IOException)
            {
                disconnectReason = "Sunucu ile ağ bağlantısı koptu.";
            }
            catch (SocketException ex)
            {
                disconnectReason = $"Ağ hatası ({ex.SocketErrorCode}): Bağlantı koptu.";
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
            try { _writer?.Dispose(); } catch { }
            try { _reader?.Dispose(); } catch { }
            try { _tcpClient?.Close(); } catch { }
            try { _tcpClient?.Dispose(); } catch { }
            try { _cts?.Dispose(); } catch { }

            _writer = null;
            _reader = null;
            _tcpClient = null;
            _cts = null;
        }

        private static void CleanupSocketResources(TcpClient tcpClient)
        {
            try { tcpClient.Close(); } catch { }
            try { tcpClient.Dispose(); } catch { }
        }

        public void Dispose()
        {
            IsConnected = false;
            try { _cts?.Cancel(); } catch { }
            DisposeConnectionResources();
            _writeLock.Dispose();
        }
    }
}

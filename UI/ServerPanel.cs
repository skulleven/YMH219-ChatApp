using ChatApp.Models;
using ChatApp.Networking;
using ChatApp.Services;

namespace ChatApp.UI
{
    public sealed class ServerPanel : UserControl
    {
        private readonly ChatServer _server = new();
        private readonly ChatHistoryService _logHistory = new();

        private TextBox _txtPort = null!;
        private Button _btnStart = null!;
        private Button _btnStop = null!;
        private Label _lblStatus = null!;
        private Label _lblLocalIps = null!;

        private GroupBox _grpClients = null!;
        private ListView _lvClients = null!;
        private Button _btnKickClient = null!;

        private RichTextBox _rtbLog = null!;
        private TextBox _txtAnnouncement = null!;
        private Button _btnSendAnnouncement = null!;
        private Button _btnSaveLog = null!;
        private Button _btnClearLog = null!;

        public bool IsServerRunning => _server.IsRunning;
        public event Action<bool, string>? ServerStatusChanged;

        public ServerPanel()
        {
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            Dock = DockStyle.Fill;

            InitializeLayout();
            WireServerEvents();
            RefreshLocalIps();
        }

        private void InitializeLayout()
        {
            var rootLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Padding = new Padding(12)
            };
            rootLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rootLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            // Top configuration panel
            var grpConfig = new GroupBox
            {
                Text = "Sunucu Kontrol Paneli",
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(10, 8, 10, 10),
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var configTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 6,
                RowCount = 2,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };
            configTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            configTable.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 95));
            configTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            configTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            configTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            configTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var lblPort = new Label
            {
                Text = "Dinleme Portu:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 6, 4)
            };

            _txtPort = new TextBox
            {
                Text = "5000",
                Width = 85,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 3, 8, 4)
            };

            _btnStart = new Button
            {
                Text = "Sunucuyu Başlat",
                AutoSize = true,
                MinimumSize = new Size(130, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(22, 163, 74),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(4, 1, 6, 4)
            };
            _btnStart.FlatAppearance.BorderSize = 0;
            _btnStart.Click += BtnStart_Click;

            _btnStop = new Button
            {
                Text = "Sunucuyu Durdur",
                AutoSize = true,
                MinimumSize = new Size(130, 32),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 10, 4)
            };
            _btnStop.FlatAppearance.BorderSize = 0;
            _btnStop.Click += BtnStop_Click;

            _lblStatus = new Label
            {
                Text = "● Durduruldu",
                AutoSize = true,
                Anchor = AnchorStyles.Right,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = new Padding(8, 6, 4, 4)
            };

            _lblLocalIps = new Label
            {
                Text = "Yerel IP Adresleri: 127.0.0.1",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                ForeColor = Color.FromArgb(71, 85, 105),
                Font = new Font("Segoe UI", 9f, FontStyle.Regular),
                Margin = new Padding(0, 4, 0, 0)
            };

            configTable.Controls.Add(lblPort, 0, 0);
            configTable.Controls.Add(_txtPort, 1, 0);
            configTable.Controls.Add(_btnStart, 2, 0);
            configTable.Controls.Add(_btnStop, 3, 0);
            configTable.Controls.Add(_lblStatus, 5, 0);
            configTable.Controls.Add(_lblLocalIps, 0, 1);
            configTable.SetColumnSpan(_lblLocalIps, 6);

            grpConfig.Controls.Add(configTable);

            // Split container for clients list and server logs
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                SplitterDistance = 215,
                SplitterWidth = 8,
                Margin = new Padding(0, 10, 0, 0),
                BackColor = Color.FromArgb(248, 250, 252)
            };

            // Top: Connected clients
            _grpClients = new GroupBox
            {
                Text = "Bağlı İstemciler (0)",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var clientLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };
            clientLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            clientLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _lvClients = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };
            _lvClients.Columns.Add("Kullanıcı Adı", 160);
            _lvClients.Columns.Add("IP Adresi", 150);
            _lvClients.Columns.Add("Port", 85);
            _lvClients.Columns.Add("Oda", 130);
            _lvClients.Columns.Add("Bağlanma Zamanı", 145);
            _lvClients.SelectedIndexChanged += (_, _) =>
            {
                _btnKickClient.Enabled = _server.IsRunning && _lvClients.SelectedItems.Count > 0;
            };

            var clientActions = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                FlowDirection = FlowDirection.RightToLeft,
                Margin = new Padding(0, 6, 0, 0)
            };

            _btnKickClient = new Button
            {
                Text = "Seçili İstemciyi Çıkar",
                AutoSize = true,
                MinimumSize = new Size(150, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(185, 28, 28),
                Enabled = false,
                Cursor = Cursors.Hand
            };
            _btnKickClient.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnKickClient.Click += BtnKickClient_Click;

            clientActions.Controls.Add(_btnKickClient);
            clientLayout.Controls.Add(_lvClients, 0, 0);
            clientLayout.Controls.Add(clientActions, 0, 1);
            _grpClients.Controls.Add(clientLayout);

            // Bottom: Server log and announcement bar
            var grpLog = new GroupBox
            {
                Text = "Sunucu Olay Günlüğü",
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var logLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 2,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };
            logLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            logLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            _rtbLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(250, 251, 252),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 9.5f, FontStyle.Regular),
                DetectUrls = false
            };

            var bottomBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 8, 0, 0)
            };
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _txtAnnouncement = new TextBox
            {
                Dock = DockStyle.Fill,
                PlaceholderText = "Tüm istemcilere sunucu duyurusu yazın...",
                Enabled = false,
                Margin = new Padding(0, 3, 6, 0)
            };
            _txtAnnouncement.KeyDown += TxtAnnouncement_KeyDown;

            _btnSendAnnouncement = new Button
            {
                Text = "Duyuru Gönder",
                AutoSize = true,
                MinimumSize = new Size(115, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnSendAnnouncement.FlatAppearance.BorderSize = 0;
            _btnSendAnnouncement.Click += BtnSendAnnouncement_Click;

            _btnSaveLog = new Button
            {
                Text = "Günlüğü Kaydet",
                AutoSize = true,
                MinimumSize = new Size(115, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnSaveLog.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnSaveLog.Click += BtnSaveLog_Click;

            _btnClearLog = new Button
            {
                Text = "Temizle",
                AutoSize = true,
                MinimumSize = new Size(78, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            _btnClearLog.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnClearLog.Click += (_, _) =>
            {
                _rtbLog.Clear();
                _logHistory.Clear();
            };

            bottomBar.Controls.Add(_txtAnnouncement, 0, 0);
            bottomBar.Controls.Add(_btnSendAnnouncement, 1, 0);
            bottomBar.Controls.Add(_btnSaveLog, 2, 0);
            bottomBar.Controls.Add(_btnClearLog, 3, 0);

            logLayout.Controls.Add(_rtbLog, 0, 0);
            logLayout.Controls.Add(bottomBar, 0, 1);
            grpLog.Controls.Add(logLayout);

            split.Panel1.Controls.Add(_grpClients);
            split.Panel2.Controls.Add(grpLog);

            rootLayout.Controls.Add(grpConfig, 0, 0);
            rootLayout.Controls.Add(split, 0, 1);
            Controls.Add(rootLayout);
        }

        private void WireServerEvents()
        {
            _server.LogReceived += line => RunOnUi(() => AppendLog(line));
            _server.ClientsChanged += clients => RunOnUi(() => UpdateClientList(clients));
            _server.RunningStateChanged += isRunning => RunOnUi(() => UpdateRunningState(isRunning));
        }

        private void RefreshLocalIps()
        {
            var ips = ChatServer.GetLocalIPv4Addresses();
            _lblLocalIps.Text = $"Bağlantı için Yerel IP Adresleri: {string.Join("  |  ", ips)}";
        }

        public async Task StartServerAsync(int? portOverride = null)
        {
            if (portOverride.HasValue)
            {
                _txtPort.Text = portOverride.Value.ToString();
            }

            if (!int.TryParse(_txtPort.Text.Trim(), out int port) || port < 1 || port > 65535)
            {
                MessageBox.Show(
                    "Lütfen 1 ile 65535 arasında geçerli bir port numarası girin.",
                    "Geçersiz Port",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            try
            {
                await _server.StartAsync(port);
            }
            catch (Exception ex)
            {
                AppendLog($"[{DateTime.Now:HH:mm:ss}] [HATA] {ex.Message}");
                MessageBox.Show(
                    $"Sunucu başlatılamadı:\n{ex.Message}",
                    "Sunucu Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        public async Task ShutdownAsync()
        {
            try
            {
                await _server.StopAsync();
            }
            catch
            {
                // Ensure clean shutdown on window close.
            }
        }

        private async void BtnStart_Click(object? sender, EventArgs e)
        {
            await StartServerAsync();
        }

        private async void BtnStop_Click(object? sender, EventArgs e)
        {
            _btnStop.Enabled = false;
            try
            {
                await _server.StopAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Sunucu durdurulurken hata oluştu:\n{ex.Message}",
                    "Sunucu Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private async void BtnKickClient_Click(object? sender, EventArgs e)
        {
            if (_lvClients.SelectedItems.Count == 0)
                return;

            string username = _lvClients.SelectedItems[0].Text;
            try
            {
                await _server.KickClientAsync(username);
            }
            catch (Exception ex)
            {
                AppendLog($"[{DateTime.Now:HH:mm:ss}] [HATA] İstemci çıkarılamadı: {ex.Message}");
            }
        }

        private async void BtnSendAnnouncement_Click(object? sender, EventArgs e)
        {
            await SendAnnouncementAsync();
        }

        private async void TxtAnnouncement_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendAnnouncementAsync();
            }
        }

        private async Task SendAnnouncementAsync()
        {
            string text = _txtAnnouncement.Text.Trim();
            if (string.IsNullOrWhiteSpace(text) || !_server.IsRunning)
                return;

            try
            {
                await _server.BroadcastAnnouncementAsync(text);
                _txtAnnouncement.Clear();
            }
            catch (Exception ex)
            {
                AppendLog($"[{DateTime.Now:HH:mm:ss}] [HATA] Duyuru gönderilemedi: {ex.Message}");
            }
        }

        private async void BtnSaveLog_Click(object? sender, EventArgs e)
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Sunucu Günlüğünü Kaydet",
                Filter = "Metin Dosyası (*.txt)|*.txt|Günlük Dosyası (*.log)|*.log|Tüm Dosyalar (*.*)|*.*",
                FileName = $"sunucu-gunlugu-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                await _logHistory.ExportToFileAsync(dialog.FileName, $"YMH219 ChatApp Sunucu Günlüğü (Port {_server.Port})");
                MessageBox.Show(
                    $"Sunucu günlüğü kaydedildi:\n{dialog.FileName}",
                    "Kaydedildi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Günlük kaydedilemedi:\n{ex.Message}",
                    "Dosya Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void UpdateRunningState(bool isRunning)
        {
            _txtPort.Enabled = !isRunning;
            _btnStart.Enabled = !isRunning;
            _btnStop.Enabled = isRunning;
            _txtAnnouncement.Enabled = isRunning;
            _btnSendAnnouncement.Enabled = isRunning;
            _btnKickClient.Enabled = isRunning && _lvClients.SelectedItems.Count > 0;

            if (isRunning)
            {
                _lblStatus.Text = $"● Çalışıyor (Port: {_server.Port})";
                _lblStatus.ForeColor = Color.FromArgb(22, 163, 74);
                ServerStatusChanged?.Invoke(true, $"Sunucu aktif (Port {_server.Port})");
            }
            else
            {
                _lblStatus.Text = "● Durduruldu";
                _lblStatus.ForeColor = Color.FromArgb(100, 116, 139);
                ServerStatusChanged?.Invoke(false, "Sunucu durduruldu");
            }
        }

        private void UpdateClientList(IReadOnlyList<ClientInfo> clients)
        {
            _lvClients.BeginUpdate();
            try
            {
                _lvClients.Items.Clear();
                foreach (ClientInfo client in clients)
                {
                    var item = new ListViewItem(client.Username);
                    item.SubItems.Add(client.IpAddress);
                    item.SubItems.Add(client.Port.ToString());
                    item.SubItems.Add(client.Room);
                    item.SubItems.Add(client.ConnectedAtDisplay);
                    _lvClients.Items.Add(item);
                }
            }
            finally
            {
                _lvClients.EndUpdate();
            }

            _grpClients.Text = $"Bağlı İstemciler ({clients.Count})";
            _btnKickClient.Enabled = _server.IsRunning && _lvClients.SelectedItems.Count > 0;
        }

        private void AppendLog(string line)
        {
            _logHistory.AddEntry(line);

            Color color = Color.FromArgb(30, 41, 59);
            if (line.Contains("[HATA]", StringComparison.Ordinal))
                color = Color.FromArgb(185, 28, 28);
            else if (line.Contains("[ÖZEL]", StringComparison.Ordinal))
                color = Color.FromArgb(124, 58, 237);
            else if (line.Contains("Bağlandı:", StringComparison.Ordinal) || line.Contains("başlatıldı", StringComparison.OrdinalIgnoreCase))
                color = Color.FromArgb(21, 128, 61);
            else if (line.Contains("Ayrıldı:", StringComparison.Ordinal) || line.Contains("durduruldu", StringComparison.OrdinalIgnoreCase))
                color = Color.FromArgb(180, 83, 9);

            _rtbLog.SelectionStart = _rtbLog.TextLength;
            _rtbLog.SelectionLength = 0;
            _rtbLog.SelectionColor = color;
            _rtbLog.AppendText(line + Environment.NewLine);
            _rtbLog.SelectionColor = _rtbLog.ForeColor;
            _rtbLog.ScrollToCaret();
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed)
                return;

            if (InvokeRequired)
            {
                try { BeginInvoke(action); } catch { }
            }
            else
            {
                action();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _server.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

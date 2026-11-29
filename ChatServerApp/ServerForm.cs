using ChatCore;

namespace ChatServerApp
{
    public sealed class ServerForm : Form
    {
        private readonly ChatServer _server = new();
        private readonly ChatHistoryService _logHistory = new();
        private ServerConfig _config;
        private bool _isClosing;

        private TextBox _txtBindAddress = null!;
        private TextBox _txtPort = null!;
        private Button _btnStart = null!;
        private Button _btnStop = null!;
        private Button _btnReloadConfig = null!;
        private Label _lblLocalIps = null!;

        private GroupBox _grpClients = null!;
        private ListView _lvClients = null!;
        private Button _btnKickClient = null!;

        private RichTextBox _rtbLog = null!;
        private TextBox _txtAnnouncement = null!;
        private Button _btnSendAnnouncement = null!;
        private Button _btnSaveLog = null!;
        private Button _btnClearLog = null!;

        private ToolStripStatusLabel _lblStatus = null!;

        public bool IsServerRunning => _server.IsRunning;

        public ServerForm(string? configPath = null)
        {
            _config = ServerConfig.LoadOrCreate(configPath);

            Text = "Sunucu";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(860, 580);
            MinimumSize = new Size(760, 480);

            InitializeLayout();
            ApplyConfigToUi();
            WireEvents();

            Shown += ServerForm_Shown;
            FormClosing += ServerForm_FormClosing;
        }

        private void InitializeLayout()
        {
            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 68,
                Padding = new Padding(10, 8, 10, 4)
            };

            var topControls = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 32,
                WrapContents = false
            };

            topControls.Controls.Add(new Label { Text = "Bind IP:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            _txtBindAddress = new TextBox { Width = 110, Margin = new Padding(0, 3, 10, 0) };
            topControls.Controls.Add(_txtBindAddress);

            topControls.Controls.Add(new Label { Text = "Port:", AutoSize = true, Margin = new Padding(0, 6, 4, 0) });
            _txtPort = new TextBox { Width = 70, Margin = new Padding(0, 3, 12, 0) };
            topControls.Controls.Add(_txtPort);

            _btnStart = new Button { Text = "Sunucuyu Başlat", Width = 115, Height = 26, Margin = new Padding(0, 1, 6, 0) };
            _btnStart.Click += BtnStart_Click;
            topControls.Controls.Add(_btnStart);

            _btnStop = new Button { Text = "Sunucuyu Durdur", Width = 115, Height = 26, Enabled = false, Margin = new Padding(0, 1, 6, 0) };
            _btnStop.Click += BtnStop_Click;
            topControls.Controls.Add(_btnStop);

            _btnReloadConfig = new Button { Text = "JSON Yenile", Width = 95, Height = 26, Margin = new Padding(0, 1, 0, 0) };
            _btnReloadConfig.Click += BtnReloadConfig_Click;
            topControls.Controls.Add(_btnReloadConfig);

            _lblLocalIps = new Label
            {
                Dock = DockStyle.Bottom,
                Height = 20,
                Text = $"Yerel IP Adresleri: {string.Join(", ", ChatServer.GetLocalIPv4Addresses())}  |  Ayar Dosyası: serverconfig.json"
            };

            topPanel.Controls.Add(topControls);
            topPanel.Controls.Add(_lblLocalIps);

            var mainSplit = new SplitContainer
            {
                Size = new Size(840, 460),
                Dock = DockStyle.Fill,
                Orientation = Orientation.Horizontal,
                Padding = new Padding(10, 4, 10, 6)
            };
            mainSplit.Panel1MinSize = 140;
            mainSplit.Panel2MinSize = 140;
            mainSplit.SplitterDistance = 210;

            // Connected clients group
            _grpClients = new GroupBox
            {
                Text = "Bağlı İstemciler (0)",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            _lvClients = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                MultiSelect = false
            };
            _lvClients.Columns.Add("Kullanıcı Adı", 150);
            _lvClients.Columns.Add("IP Adresi", 145);
            _lvClients.Columns.Add("Port", 80);
            _lvClients.Columns.Add("Oda", 120);
            _lvClients.Columns.Add("Bağlanma Zamanı", 140);
            _lvClients.SelectedIndexChanged += (_, _) =>
            {
                _btnKickClient.Enabled = _server.IsRunning && _lvClients.SelectedItems.Count > 0;
            };

            var clientButtonPanel = new Panel { Dock = DockStyle.Bottom, Height = 32, Padding = new Padding(0, 6, 0, 0) };
            _btnKickClient = new Button
            {
                Text = "Seçili İstemciyi Çıkar",
                Width = 145,
                Height = 25,
                Dock = DockStyle.Right,
                Enabled = false
            };
            _btnKickClient.Click += BtnKickClient_Click;
            clientButtonPanel.Controls.Add(_btnKickClient);

            _grpClients.Controls.Add(_lvClients);
            _grpClients.Controls.Add(clientButtonPanel);

            // Server log group
            var grpLog = new GroupBox
            {
                Text = "Sunucu Günlüğü",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            _rtbLog = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                DetectUrls = false
            };

            var bottomBar = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(0, 6, 0, 0)
            };
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            bottomBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _txtAnnouncement = new TextBox
            {
                Dock = DockStyle.Fill,
                PlaceholderText = "Tüm istemcilere duyuru yazın...",
                Enabled = false,
                Margin = new Padding(0, 2, 6, 0)
            };
            _txtAnnouncement.KeyDown += TxtAnnouncement_KeyDown;

            _btnSendAnnouncement = new Button
            {
                Text = "Duyuru Gönder",
                Width = 105,
                Height = 26,
                Enabled = false,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnSendAnnouncement.Click += BtnSendAnnouncement_Click;

            _btnSaveLog = new Button
            {
                Text = "Günlüğü Kaydet",
                Width = 105,
                Height = 26,
                Margin = new Padding(0, 0, 6, 0)
            };
            _btnSaveLog.Click += BtnSaveLog_Click;

            _btnClearLog = new Button
            {
                Text = "Temizle",
                Width = 75,
                Height = 26,
                Margin = new Padding(0)
            };
            _btnClearLog.Click += (_, _) =>
            {
                _rtbLog.Clear();
                _logHistory.Clear();
            };

            bottomBar.Controls.Add(_txtAnnouncement, 0, 0);
            bottomBar.Controls.Add(_btnSendAnnouncement, 1, 0);
            bottomBar.Controls.Add(_btnSaveLog, 2, 0);
            bottomBar.Controls.Add(_btnClearLog, 3, 0);

            grpLog.Controls.Add(_rtbLog);
            grpLog.Controls.Add(bottomBar);

            mainSplit.Panel1.Controls.Add(_grpClients);
            mainSplit.Panel2.Controls.Add(grpLog);

            var statusStrip = new StatusStrip();
            _lblStatus = new ToolStripStatusLabel("Durum: Durduruldu");
            statusStrip.Items.Add(_lblStatus);

            Controls.Add(mainSplit);
            Controls.Add(topPanel);
            Controls.Add(statusStrip);
        }

        private void ApplyConfigToUi()
        {
            _txtBindAddress.Text = _config.BindAddress;
            _txtPort.Text = _config.Port.ToString();

            if (_config.SaveLogsToFile && !string.IsNullOrWhiteSpace(_config.LogFilePath))
            {
                try
                {
                    string logPath = Path.IsPathRooted(_config.LogFilePath)
                        ? _config.LogFilePath
                        : Path.Combine(AppContext.BaseDirectory, _config.LogFilePath);
                    _logHistory.EnableAutoSave(logPath, $"Sunucu Günlüğü (Port {_config.Port})");
                }
                catch
                {
                    // Ignore auto-log startup error.
                }
            }
            else
            {
                _logHistory.DisableAutoSave();
            }
        }

        private void WireEvents()
        {
            _server.LogReceived += line => RunOnUi(() => AppendLog(line));
            _server.ClientsChanged += clients => RunOnUi(() => UpdateClientList(clients));
            _server.RunningStateChanged += isRunning => RunOnUi(() => UpdateRunningState(isRunning));
        }

        private async void ServerForm_Shown(object? sender, EventArgs e)
        {
            if (_config.AutoStart && !_server.IsRunning)
            {
                await StartServerAsync();
            }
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

            _config.BindAddress = string.IsNullOrWhiteSpace(_txtBindAddress.Text) ? "0.0.0.0" : _txtBindAddress.Text.Trim();
            _config.Port = port;

            try
            {
                await _server.StartAsync(_config);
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

        public async Task StopServerAsync()
        {
            try
            {
                await _server.StopAsync();
            }
            catch (Exception ex)
            {
                AppendLog($"[{DateTime.Now:HH:mm:ss}] [HATA] {ex.Message}");
            }
        }

        private async void BtnStart_Click(object? sender, EventArgs e)
        {
            await StartServerAsync();
        }

        private async void BtnStop_Click(object? sender, EventArgs e)
        {
            _btnStop.Enabled = false;
            await StopServerAsync();
        }

        private void BtnReloadConfig_Click(object? sender, EventArgs e)
        {
            if (_server.IsRunning)
            {
                MessageBox.Show(
                    "Ayarları yenilemek için önce sunucuyu durdurun.",
                    "Bilgi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
                return;
            }

            _config = ServerConfig.LoadOrCreate();
            ApplyConfigToUi();
            AppendLog($"[{DateTime.Now:HH:mm:ss}] serverconfig.json yeniden yüklendi (Bind: {_config.BindAddress}, Port: {_config.Port}, Odalar: {string.Join(", ", _config.GetNormalizedRooms())})");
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
                await _logHistory.ExportToFileAsync(dialog.FileName, $"Sunucu Günlüğü (Port {_server.Port})");
                MessageBox.Show("Sunucu günlüğü kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Günlük kaydedilemedi:\n{ex.Message}", "Hata", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UpdateRunningState(bool isRunning)
        {
            _txtBindAddress.Enabled = !isRunning;
            _txtPort.Enabled = !isRunning;
            _btnStart.Enabled = !isRunning;
            _btnStop.Enabled = isRunning;
            _btnReloadConfig.Enabled = !isRunning;
            _txtAnnouncement.Enabled = isRunning;
            _btnSendAnnouncement.Enabled = isRunning;
            _btnKickClient.Enabled = isRunning && _lvClients.SelectedItems.Count > 0;

            _lblStatus.Text = isRunning
                ? $"Durum: Çalışıyor ({_server.BindAddress}:{_server.Port})"
                : "Durum: Durduruldu";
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
            _rtbLog.AppendText(line + Environment.NewLine);
            _rtbLog.ScrollToCaret();
        }

        private async void ServerForm_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (_isClosing || !_server.IsRunning)
                return;

            e.Cancel = true;
            _isClosing = true;
            await StopServerAsync();
            Close();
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

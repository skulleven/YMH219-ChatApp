using ChatApp.Models;
using ChatApp.Networking;
using ChatApp.Services;

namespace ChatApp.UI
{
    public sealed class ClientPanel : UserControl
    {
        private const string EveryoneTarget = "Herkes (Oda)";

        private readonly ChatClientService _client = new();
        private readonly ChatHistoryService _history = new();

        private TextBox _txtHost = null!;
        private TextBox _txtPort = null!;
        private TextBox _txtUsername = null!;
        private ComboBox _cmbRoom = null!;
        private Button _btnConnect = null!;
        private Button _btnDisconnect = null!;
        private Label _lblStatus = null!;

        private Label _lblActiveRoom = null!;
        private Button _btnSwitchRoom = null!;
        private Button _btnSaveHistory = null!;
        private CheckBox _chkAutoSave = null!;

        private RichTextBox _rtbMessages = null!;
        private ComboBox _cmbRecipient = null!;
        private TextBox _txtMessage = null!;
        private Button _btnSend = null!;

        private Label _lblOnlineHeader = null!;
        private ListBox _lstOnlineUsers = null!;

        public bool IsConnected => _client.IsConnected;
        public string ConnectedUsername => _client.Username;
        public event Action<bool, string>? ClientStatusChanged;

        public ClientPanel()
        {
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            Dock = DockStyle.Fill;

            InitializeLayout();
            WireClientEvents();
            UpdateConnectedUiState(false, "Bağlı değil");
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

            // Top: Connection settings
            var grpConnection = new GroupBox
            {
                Text = "İstemci Bağlantı Ayarları",
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(10, 8, 10, 10),
                BackColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59)
            };

            var connGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 10,
                RowCount = 2,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular)
            };
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); // IP lbl
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125)); // IP txt
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); // Port lbl
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 72)); // Port txt
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); // User lbl
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130)); // User txt
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); // Room lbl
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115)); // Room cmb
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize)); // Connect btn
            connGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f)); // Disconnect btn

            var lblHost = new Label { Text = "Sunucu IP:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 4) };
            _txtHost = new TextBox { Text = "127.0.0.1", Dock = DockStyle.Fill, Margin = new Padding(0, 3, 8, 4) };

            var lblPort = new Label { Text = "Port:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 4) };
            _txtPort = new TextBox { Text = "5000", Dock = DockStyle.Fill, Margin = new Padding(0, 3, 8, 4) };

            var lblUser = new Label { Text = "Kullanıcı Adı:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 4) };
            _txtUsername = new TextBox { PlaceholderText = "Örn: ahmet", Dock = DockStyle.Fill, Margin = new Padding(0, 3, 8, 4) };
            _txtUsername.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !_client.IsConnected)
                {
                    e.SuppressKeyPress = true;
                    _btnConnect.PerformClick();
                }
            };

            var lblRoom = new Label { Text = "Oda:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 4, 4) };
            _cmbRoom = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDown,
                Margin = new Padding(0, 3, 8, 4)
            };
            _cmbRoom.Items.AddRange(["#genel", "#yazilim", "#sohbet"]);
            _cmbRoom.Text = "#genel";

            _btnConnect = new Button
            {
                Text = "Bağlan",
                AutoSize = true,
                MinimumSize = new Size(92, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(2, 1, 6, 4)
            };
            _btnConnect.FlatAppearance.BorderSize = 0;
            _btnConnect.Click += BtnConnect_Click;

            _btnDisconnect = new Button
            {
                Text = "Bağlantıyı Kes",
                AutoSize = true,
                MinimumSize = new Size(116, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(220, 38, 38),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 0, 4)
            };
            _btnDisconnect.FlatAppearance.BorderSize = 0;
            _btnDisconnect.Click += BtnDisconnect_Click;

            _lblStatus = new Label
            {
                Text = "● Bağlı Değil",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = new Padding(0, 4, 0, 0)
            };

            connGrid.Controls.Add(lblHost, 0, 0);
            connGrid.Controls.Add(_txtHost, 1, 0);
            connGrid.Controls.Add(lblPort, 2, 0);
            connGrid.Controls.Add(_txtPort, 3, 0);
            connGrid.Controls.Add(lblUser, 4, 0);
            connGrid.Controls.Add(_txtUsername, 5, 0);
            connGrid.Controls.Add(lblRoom, 6, 0);
            connGrid.Controls.Add(_cmbRoom, 7, 0);
            connGrid.Controls.Add(_btnConnect, 8, 0);
            connGrid.Controls.Add(_btnDisconnect, 9, 0);
            connGrid.Controls.Add(_lblStatus, 0, 1);
            connGrid.SetColumnSpan(_lblStatus, 10);

            grpConnection.Controls.Add(connGrid);

            // Main chat area split: Left = messages + send bar, Right = online users
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                SplitterWidth = 8,
                Margin = new Padding(0, 10, 0, 0),
                BackColor = Color.FromArgb(248, 250, 252)
            };
            split.Panel1MinSize = 420;
            split.Panel2MinSize = 180;

            // Left panel
            var leftCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var leftLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            leftLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            leftLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // Room toolbar
            var roomToolbar = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                WrapContents = true,
                Margin = new Padding(0, 0, 0, 6)
            };

            _lblActiveRoom = new Label
            {
                Text = "Oda: #genel",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(37, 99, 235),
                Margin = new Padding(0, 6, 10, 4)
            };

            _btnSwitchRoom = new Button
            {
                Text = "Odaya Geç",
                AutoSize = true,
                MinimumSize = new Size(92, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                Enabled = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 8, 2)
            };
            _btnSwitchRoom.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnSwitchRoom.Click += BtnSwitchRoom_Click;

            _btnSaveHistory = new Button
            {
                Text = "Geçmişi Kaydet",
                AutoSize = true,
                MinimumSize = new Size(115, 28),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(241, 245, 249),
                ForeColor = Color.FromArgb(30, 41, 59),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 1, 8, 2)
            };
            _btnSaveHistory.FlatAppearance.BorderColor = Color.FromArgb(203, 213, 225);
            _btnSaveHistory.Click += BtnSaveHistory_Click;

            _chkAutoSave = new CheckBox
            {
                Text = "Otomatik Dosyaya Kaydet",
                AutoSize = true,
                ForeColor = Color.FromArgb(71, 85, 105),
                Margin = new Padding(4, 5, 0, 2)
            };
            _chkAutoSave.CheckedChanged += ChkAutoSave_CheckedChanged;

            roomToolbar.Controls.Add(_lblActiveRoom);
            roomToolbar.Controls.Add(_btnSwitchRoom);
            roomToolbar.Controls.Add(_btnSaveHistory);
            roomToolbar.Controls.Add(_chkAutoSave);

            // Message feed
            _rtbMessages = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = Color.FromArgb(250, 251, 252),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 10f, FontStyle.Regular),
                DetectUrls = true
            };

            // Bottom send bar
            var sendBar = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                ColumnCount = 4,
                RowCount = 1,
                Margin = new Padding(0, 8, 0, 0)
            };
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 145));
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var lblTo = new Label
            {
                Text = "Alıcı:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 6, 4, 0)
            };

            _cmbRecipient = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Margin = new Padding(0, 3, 6, 0)
            };
            _cmbRecipient.Items.Add(EveryoneTarget);
            _cmbRecipient.SelectedIndex = 0;

            _txtMessage = new TextBox
            {
                Dock = DockStyle.Fill,
                PlaceholderText = "Mesajınızı yazın... (Özel mesaj için: /pm kullanıcı mesaj)",
                Enabled = false,
                Margin = new Padding(0, 3, 6, 0)
            };
            _txtMessage.KeyDown += TxtMessage_KeyDown;

            _btnSend = new Button
            {
                Text = "Mesaj Gönder",
                AutoSize = true,
                MinimumSize = new Size(115, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Enabled = false,
                Cursor = Cursors.Hand,
                Margin = new Padding(0)
            };
            _btnSend.FlatAppearance.BorderSize = 0;
            _btnSend.Click += BtnSend_Click;

            sendBar.Controls.Add(lblTo, 0, 0);
            sendBar.Controls.Add(_cmbRecipient, 1, 0);
            sendBar.Controls.Add(_txtMessage, 2, 0);
            sendBar.Controls.Add(_btnSend, 3, 0);

            leftLayout.Controls.Add(roomToolbar, 0, 0);
            leftLayout.Controls.Add(_rtbMessages, 0, 1);
            leftLayout.Controls.Add(sendBar, 0, 2);
            leftCard.Controls.Add(leftLayout);

            // Right panel: Online users
            var rightCard = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Padding = new Padding(10),
                BorderStyle = BorderStyle.FixedSingle
            };

            var rightLayout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 3
            };
            rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));

            _lblOnlineHeader = new Label
            {
                Text = "Çevrimiçi Kullanıcılar (0)",
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                Margin = new Padding(0, 0, 0, 2)
            };

            var lblHint = new Label
            {
                Text = "Özel mesaj için çift tıklayın",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = new Padding(0, 0, 0, 6)
            };

            _lstOnlineUsers = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Regular),
                IntegralHeight = false
            };
            _lstOnlineUsers.DoubleClick += LstOnlineUsers_DoubleClick;

            rightLayout.Controls.Add(_lblOnlineHeader, 0, 0);
            rightLayout.Controls.Add(lblHint, 0, 1);
            rightLayout.Controls.Add(_lstOnlineUsers, 0, 2);
            rightCard.Controls.Add(rightLayout);

            split.Panel1.Controls.Add(leftCard);
            split.Panel2.Controls.Add(rightCard);

            rootLayout.Controls.Add(grpConnection, 0, 0);
            rootLayout.Controls.Add(split, 0, 1);
            Controls.Add(rootLayout);

            Resize += (_, _) =>
            {
                if (split.Width > 650)
                {
                    int target = Math.Max(split.Panel1MinSize, split.Width - 235);
                    if (target < split.Width - split.Panel2MinSize)
                        split.SplitterDistance = target;
                }
            };
        }

        private void WireClientEvents()
        {
            _client.MessageReceived += msg => RunOnUi(() => HandleIncomingMessage(msg));
            _client.ConnectionStateChanged += (connected, info) => RunOnUi(() => UpdateConnectedUiState(connected, info));
            _client.ErrorOccurred += err => RunOnUi(() => AppendSystemLine($"[HATA] {err}", Color.FromArgb(185, 28, 28)));
        }

        public void ConfigureDefaults(string host, int port, string username, string room = "#genel")
        {
            _txtHost.Text = host;
            _txtPort.Text = port.ToString();
            _txtUsername.Text = username;
            _cmbRoom.Text = room;
        }

        public async Task ConnectNowAsync()
        {
            if (_client.IsConnected)
                return;

            string host = _txtHost.Text.Trim();
            string username = _txtUsername.Text.Trim();
            string room = _cmbRoom.Text.Trim();

            if (!int.TryParse(_txtPort.Text.Trim(), out int port) || port < 1 || port > 65535)
            {
                MessageBox.Show(
                    "Lütfen 1 ile 65535 arasında geçerli bir port numarası girin.",
                    "Geçersiz Port",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBox.Show(
                    "Bağlanmak için bir kullanıcı adı girmelisiniz.",
                    "Eksik Bilgi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                _txtUsername.Focus();
                return;
            }

            _btnConnect.Enabled = false;
            _lblStatus.Text = "● Bağlanılıyor...";
            _lblStatus.ForeColor = Color.FromArgb(217, 119, 6);

            try
            {
                await _client.ConnectAsync(host, port, username, room);
                _txtMessage.Focus();
            }
            catch (Exception ex)
            {
                UpdateConnectedUiState(false, "Bağlantı başarısız");
                AppendSystemLine($"[HATA] {ex.Message}", Color.FromArgb(185, 28, 28));
                MessageBox.Show(
                    $"Sunucuya bağlanılamadı:\n{ex.Message}",
                    "Bağlantı Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        public async Task DisconnectNowAsync()
        {
            try
            {
                await _client.DisconnectAsync("Bağlantı kullanıcı tarafından kesildi.");
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Bağlantı kesilirken hata oluştu: {ex.Message}", Color.FromArgb(185, 28, 28));
            }
        }

        public async Task SendTextAsync(string text, string? privateTarget = null)
        {
            if (!_client.IsConnected || string.IsNullOrWhiteSpace(text))
                return;

            string trimmed = text.Trim();

            if (!string.IsNullOrWhiteSpace(privateTarget))
            {
                await _client.SendPrivateMessageAsync(privateTarget, trimmed);
                return;
            }

            // Support slash command /pm <user> <message> or /w <user> <message>
            if (trimmed.StartsWith("/pm ", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("/w ", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = trimmed.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3)
                {
                    AppendSystemLine("[HATA] Kullanım: /pm <kullanıcı_adı> <mesaj>", Color.FromArgb(185, 28, 28));
                    return;
                }

                await _client.SendPrivateMessageAsync(parts[1], parts[2]);
                return;
            }

            string selectedTarget = _cmbRecipient.SelectedItem?.ToString() ?? EveryoneTarget;
            if (selectedTarget != EveryoneTarget)
            {
                await _client.SendPrivateMessageAsync(selectedTarget, trimmed);
            }
            else
            {
                await _client.SendRoomMessageAsync(trimmed);
            }
        }

        private async void BtnConnect_Click(object? sender, EventArgs e)
        {
            await ConnectNowAsync();
        }

        private async void BtnDisconnect_Click(object? sender, EventArgs e)
        {
            _btnDisconnect.Enabled = false;
            await DisconnectNowAsync();
        }

        private async void BtnSwitchRoom_Click(object? sender, EventArgs e)
        {
            if (!_client.IsConnected)
                return;

            string targetRoom = _cmbRoom.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetRoom))
                return;

            try
            {
                await _client.ChangeRoomAsync(targetRoom);
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Oda değiştirilemedi: {ex.Message}", Color.FromArgb(185, 28, 28));
            }
        }

        private async void BtnSend_Click(object? sender, EventArgs e)
        {
            await SendCurrentInputAsync();
        }

        private async void TxtMessage_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await SendCurrentInputAsync();
            }
        }

        private async Task SendCurrentInputAsync()
        {
            string text = _txtMessage.Text.Trim();
            if (string.IsNullOrWhiteSpace(text) || !_client.IsConnected)
                return;

            try
            {
                await SendTextAsync(text);
                _txtMessage.Clear();
                _txtMessage.Focus();
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Mesaj gönderilemedi: {ex.Message}", Color.FromArgb(185, 28, 28));
            }
        }

        private void LstOnlineUsers_DoubleClick(object? sender, EventArgs e)
        {
            if (_lstOnlineUsers.SelectedItem is not string entry)
                return;

            string username = ExtractUsername(entry);
            if (string.Equals(username, _client.Username, StringComparison.OrdinalIgnoreCase))
            {
                _cmbRecipient.SelectedItem = EveryoneTarget;
                return;
            }

            if (_cmbRecipient.Items.Contains(username))
            {
                _cmbRecipient.SelectedItem = username;
                _txtMessage.Focus();
            }
        }

        private async void BtnSaveHistory_Click(object? sender, EventArgs e)
        {
            using var dialog = new SaveFileDialog
            {
                Title = "Mesaj Geçmişini Kaydet",
                Filter = "Metin Dosyası (*.txt)|*.txt|Günlük Dosyası (*.log)|*.log|Tüm Dosyalar (*.*)|*.*",
                FileName = $"sohbet-gecmisi-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;

            try
            {
                string title = string.IsNullOrWhiteSpace(_client.Username)
                    ? "YMH219 ChatApp Mesaj Geçmişi"
                    : $"YMH219 ChatApp Mesaj Geçmişi ({_client.Username})";

                await _history.ExportToFileAsync(dialog.FileName, title);
                MessageBox.Show(
                    $"Mesaj geçmişi kaydedildi:\n{dialog.FileName}",
                    "Kaydedildi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Mesaj geçmişi kaydedilemedi:\n{ex.Message}",
                    "Dosya Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            }
        }

        private void ChkAutoSave_CheckedChanged(object? sender, EventArgs e)
        {
            if (_chkAutoSave.Checked)
            {
                using var dialog = new SaveFileDialog
                {
                    Title = "Otomatik Kayıt Dosyasını Seçin",
                    Filter = "Metin Dosyası (*.txt)|*.txt|Günlük Dosyası (*.log)|*.log",
                    FileName = $"otomatik-sohbet-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
                };

                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    _chkAutoSave.CheckedChanged -= ChkAutoSave_CheckedChanged;
                    _chkAutoSave.Checked = false;
                    _chkAutoSave.CheckedChanged += ChkAutoSave_CheckedChanged;
                    return;
                }

                try
                {
                    _history.EnableAutoSave(dialog.FileName, $"YMH219 ChatApp Otomatik Kayıt ({_client.Username})");
                    AppendSystemLine($"Otomatik kayıt etkinleştirildi: {dialog.FileName}", Color.FromArgb(21, 128, 61));
                }
                catch (Exception ex)
                {
                    _chkAutoSave.CheckedChanged -= ChkAutoSave_CheckedChanged;
                    _chkAutoSave.Checked = false;
                    _chkAutoSave.CheckedChanged += ChkAutoSave_CheckedChanged;
                    MessageBox.Show($"Otomatik kayıt başlatılamadı:\n{ex.Message}", "Dosya Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            else
            {
                _history.DisableAutoSave();
                AppendSystemLine("Otomatik kayıt devre dışı bırakıldı.", Color.FromArgb(100, 116, 139));
            }
        }

        private void HandleIncomingMessage(ChatMessage msg)
        {
            if (msg.Type == MessageType.UserList)
            {
                UpdateOnlineUsersAndRooms(msg.Users ?? [], msg.Rooms ?? []);
                return;
            }

            if (msg.Type == MessageType.System && !string.IsNullOrWhiteSpace(msg.Room))
            {
                _lblActiveRoom.Text = $"Oda: {msg.Room}";
                _cmbRoom.Text = msg.Room;
                _lblStatus.Text = $"● Bağlı: {_client.Username} @ {_client.Host}:{_client.Port} ({msg.Room})";
            }

            AppendFormattedMessage(msg);
        }

        private void UpdateOnlineUsersAndRooms(List<string> users, List<string> rooms)
        {
            _lstOnlineUsers.BeginUpdate();
            try
            {
                _lstOnlineUsers.Items.Clear();
                foreach (string user in users)
                {
                    _lstOnlineUsers.Items.Add(user);
                }
            }
            finally
            {
                _lstOnlineUsers.EndUpdate();
            }

            _lblOnlineHeader.Text = $"Çevrimiçi Kullanıcılar ({users.Count})";

            string previousSelection = _cmbRecipient.SelectedItem?.ToString() ?? EveryoneTarget;
            _cmbRecipient.BeginUpdate();
            try
            {
                _cmbRecipient.Items.Clear();
                _cmbRecipient.Items.Add(EveryoneTarget);

                foreach (string entry in users)
                {
                    string username = ExtractUsername(entry);
                    if (!string.Equals(username, _client.Username, StringComparison.OrdinalIgnoreCase) &&
                        !_cmbRecipient.Items.Contains(username))
                    {
                        _cmbRecipient.Items.Add(username);
                    }
                }

                _cmbRecipient.SelectedItem = _cmbRecipient.Items.Contains(previousSelection)
                    ? previousSelection
                    : EveryoneTarget;
            }
            finally
            {
                _cmbRecipient.EndUpdate();
            }

            if (rooms.Count > 0)
            {
                string currentRoomText = _cmbRoom.Text;
                _cmbRoom.BeginUpdate();
                try
                {
                    _cmbRoom.Items.Clear();
                    foreach (string room in rooms)
                    {
                        _cmbRoom.Items.Add(room);
                    }
                    _cmbRoom.Text = string.IsNullOrWhiteSpace(currentRoomText) ? _client.CurrentRoom : currentRoomText;
                }
                finally
                {
                    _cmbRoom.EndUpdate();
                }
            }
        }

        private void UpdateConnectedUiState(bool connected, string info)
        {
            _txtHost.Enabled = !connected;
            _txtPort.Enabled = !connected;
            _txtUsername.Enabled = !connected;
            _btnConnect.Enabled = !connected;
            _btnDisconnect.Enabled = connected;
            _btnSwitchRoom.Enabled = connected;
            _txtMessage.Enabled = connected;
            _btnSend.Enabled = connected;
            _cmbRecipient.Enabled = connected;

            if (connected)
            {
                _lblActiveRoom.Text = $"Oda: {_client.CurrentRoom}";
                _lblStatus.Text = $"● Bağlı: {_client.Username} @ {_client.Host}:{_client.Port} ({_client.CurrentRoom})";
                _lblStatus.ForeColor = Color.FromArgb(22, 163, 74);
            }
            else
            {
                _lblStatus.Text = $"● Bağlı Değil ({info})";
                _lblStatus.ForeColor = Color.FromArgb(100, 116, 139);
                _lstOnlineUsers.Items.Clear();
                _lblOnlineHeader.Text = "Çevrimiçi Kullanıcılar (0)";
                _cmbRecipient.Items.Clear();
                _cmbRecipient.Items.Add(EveryoneTarget);
                _cmbRecipient.SelectedIndex = 0;

                if (!string.IsNullOrWhiteSpace(info) && info != "Bağlı değil" && info != "Bağlantı başarısız")
                {
                    AppendSystemLine($"[SİSTEM] {info}", Color.FromArgb(180, 83, 9));
                }
            }

            ClientStatusChanged?.Invoke(connected, info);
        }

        private void AppendFormattedMessage(ChatMessage msg)
        {
            _history.AddEntry(msg.ToDisplayLine());

            string timeStr = $"[{msg.Timestamp:HH:mm:ss}] ";
            AppendColored(timeStr, Color.FromArgb(100, 116, 139), FontStyle.Regular);

            switch (msg.Type)
            {
                case MessageType.PrivateMessage:
                    AppendColored($"[ÖZEL] {msg.Sender} -> {msg.Recipient}: ", Color.FromArgb(124, 58, 237), FontStyle.Bold);
                    AppendColored(msg.Content + Environment.NewLine, Color.FromArgb(59, 7, 100), FontStyle.Regular);
                    break;

                case MessageType.RoomMessage:
                    bool isSelf = string.Equals(msg.Sender, _client.Username, StringComparison.OrdinalIgnoreCase);
                    Color senderColor = isSelf ? Color.FromArgb(29, 78, 216) : Color.FromArgb(15, 23, 42);
                    AppendColored($"[{msg.Room}] ", Color.FromArgb(71, 85, 105), FontStyle.Regular);
                    AppendColored($"{msg.Sender}: ", senderColor, FontStyle.Bold);
                    AppendColored(msg.Content + Environment.NewLine, Color.FromArgb(30, 41, 59), FontStyle.Regular);
                    break;

                case MessageType.Error:
                    AppendColored($"[HATA] {msg.Content}{Environment.NewLine}", Color.FromArgb(185, 28, 28), FontStyle.Bold);
                    break;

                default:
                    AppendColored($"[SİSTEM] {msg.Content}{Environment.NewLine}", Color.FromArgb(15, 118, 110), FontStyle.Italic);
                    break;
            }

            _rtbMessages.ScrollToCaret();
        }

        private void AppendSystemLine(string text, Color color)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {text}";
            _history.AddEntry(line);

            AppendColored($"[{DateTime.Now:HH:mm:ss}] ", Color.FromArgb(100, 116, 139), FontStyle.Regular);
            AppendColored(text + Environment.NewLine, color, FontStyle.Italic);
            _rtbMessages.ScrollToCaret();
        }

        private void AppendColored(string text, Color color, FontStyle style)
        {
            _rtbMessages.SelectionStart = _rtbMessages.TextLength;
            _rtbMessages.SelectionLength = 0;
            _rtbMessages.SelectionColor = color;
            _rtbMessages.SelectionFont = new Font(_rtbMessages.Font, style);
            _rtbMessages.AppendText(text);
            _rtbMessages.SelectionColor = _rtbMessages.ForeColor;
            _rtbMessages.SelectionFont = _rtbMessages.Font;
        }

        private static string ExtractUsername(string listEntry)
        {
            int idx = listEntry.IndexOf(" (", StringComparison.Ordinal);
            return idx > 0 ? listEntry[..idx].Trim() : listEntry.Trim();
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
                _client.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

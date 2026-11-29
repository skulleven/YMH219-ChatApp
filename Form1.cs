using ChatApp.Networking;
using ChatCore;

namespace ChatApp
{
    public partial class Form1 : Form
    {
        private const string EveryoneTarget = "Herkes (Oda)";

        private readonly ChatClientService _client = new();
        private readonly ChatHistoryService _history = new();
        private bool _isClosing;

        private TextBox _txtIp = null!;
        private TextBox _txtPort = null!;
        private TextBox _txtUsername = null!;
        private ComboBox _cmbRoom = null!;
        private Button _btnConnect = null!;
        private Button _btnDisconnect = null!;

        private Button _btnSwitchRoom = null!;
        private Button _btnSaveHistory = null!;
        private CheckBox _chkAutoSave = null!;

        private RichTextBox _rtbMessages = null!;
        private ComboBox _cmbRecipient = null!;
        private TextBox _txtMessage = null!;
        private Button _btnSend = null!;

        private GroupBox _grpUsers = null!;
        private ListBox _lstUsers = null!;

        private ToolStripStatusLabel _lblStatus = null!;

        public bool IsConnected => _client.IsConnected;

        public Form1()
        {
            InitializeComponent();
            InitializeClientLayout();
            WireClientEvents();
            UpdateConnectedUiState(false, "Bağlı değil");

            FormClosing += Form1_FormClosing;
            Disposed += (_, _) => _client.Dispose();
        }

        private void InitializeClientLayout()
        {
            // Top bar: IP, Port, Kullanıcı Adı, Oda, Bağlan, Bağlantıyı Kes
            var topBar = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                ColumnCount = 10,
                RowCount = 1,
                Padding = new Padding(10, 10, 10, 6)
            };
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // IP label
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115)); // IP textbox
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // Port label
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 65));  // Port textbox
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // Username label
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f)); // Username textbox
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // Room label
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 115)); // Room combobox
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // Connect button
            topBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));      // Disconnect button

            var lblIp = new Label { Text = "IP:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 4, 0) };
            _txtIp = new TextBox { Text = "127.0.0.1", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 0) };

            var lblPort = new Label { Text = "Port:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 4, 0) };
            _txtPort = new TextBox { Text = "5000", Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 0) };

            var lblUser = new Label { Text = "Kullanıcı Adı:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 4, 0) };
            _txtUsername = new TextBox { Dock = DockStyle.Fill, Margin = new Padding(0, 2, 8, 0) };
            _txtUsername.KeyDown += (_, e) =>
            {
                if (e.KeyCode == Keys.Enter && !_client.IsConnected)
                {
                    e.SuppressKeyPress = true;
                    _btnConnect.PerformClick();
                }
            };

            var lblRoom = new Label { Text = "Oda:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 5, 4, 0) };
            _cmbRoom = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDown,
                Margin = new Padding(0, 2, 8, 0)
            };
            _cmbRoom.Items.AddRange(["#genel", "#yazilim", "#sohbet"]);
            _cmbRoom.Text = "#genel";

            _btnConnect = new Button
            {
                Text = "Bağlan",
                Width = 82,
                Height = 25,
                Margin = new Padding(0, 1, 6, 0)
            };
            _btnConnect.Click += BtnConnect_Click;

            _btnDisconnect = new Button
            {
                Text = "Bağlantıyı Kes",
                Width = 102,
                Height = 25,
                Enabled = false,
                Margin = new Padding(0, 1, 0, 0)
            };
            _btnDisconnect.Click += BtnDisconnect_Click;

            topBar.Controls.Add(lblIp, 0, 0);
            topBar.Controls.Add(_txtIp, 1, 0);
            topBar.Controls.Add(lblPort, 2, 0);
            topBar.Controls.Add(_txtPort, 3, 0);
            topBar.Controls.Add(lblUser, 4, 0);
            topBar.Controls.Add(_txtUsername, 5, 0);
            topBar.Controls.Add(lblRoom, 6, 0);
            topBar.Controls.Add(_cmbRoom, 7, 0);
            topBar.Controls.Add(_btnConnect, 8, 0);
            topBar.Controls.Add(_btnDisconnect, 9, 0);

            // Center split: Left = Chat area + Message bar, Right = Connected users
            var mainSplit = new SplitContainer
            {
                Size = new Size(900, 460),
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                Padding = new Padding(10, 4, 10, 6),
                FixedPanel = FixedPanel.Panel2
            };
            mainSplit.Panel1MinSize = 360;
            mainSplit.Panel2MinSize = 175;
            mainSplit.SplitterDistance = 670;

            // Left: Chat GroupBox
            var grpChat = new GroupBox
            {
                Text = "Sohbet Alanı",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            var chatTools = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 30,
                WrapContents = false,
                Margin = new Padding(0, 0, 0, 4)
            };

            _btnSwitchRoom = new Button
            {
                Text = "Odaya Geç",
                Width = 85,
                Height = 24,
                Enabled = false,
                Margin = new Padding(0, 1, 6, 0)
            };
            _btnSwitchRoom.Click += BtnSwitchRoom_Click;

            _btnSaveHistory = new Button
            {
                Text = "Geçmişi Kaydet",
                Width = 105,
                Height = 24,
                Margin = new Padding(0, 1, 8, 0)
            };
            _btnSaveHistory.Click += BtnSaveHistory_Click;

            _chkAutoSave = new CheckBox
            {
                Text = "Otomatik Kaydet",
                AutoSize = true,
                Margin = new Padding(0, 4, 0, 0)
            };
            _chkAutoSave.CheckedChanged += ChkAutoSave_CheckedChanged;

            chatTools.Controls.Add(_btnSwitchRoom);
            chatTools.Controls.Add(_btnSaveHistory);
            chatTools.Controls.Add(_chkAutoSave);

            _rtbMessages = new RichTextBox
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                DetectUrls = true
            };

            // Bottom message input bar
            var sendBar = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 34,
                ColumnCount = 4,
                RowCount = 1,
                Padding = new Padding(0, 6, 0, 0)
            };
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            sendBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var lblTo = new Label
            {
                Text = "Alıcı:",
                AutoSize = true,
                Anchor = AnchorStyles.Left,
                Margin = new Padding(0, 5, 4, 0)
            };

            _cmbRecipient = new ComboBox
            {
                Dock = DockStyle.Fill,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Enabled = false,
                Margin = new Padding(0, 2, 6, 0)
            };
            _cmbRecipient.Items.Add(EveryoneTarget);
            _cmbRecipient.SelectedIndex = 0;

            _txtMessage = new TextBox
            {
                Dock = DockStyle.Fill,
                PlaceholderText = "Mesajınızı yazın... (/pm kullanıcı mesaj)",
                Enabled = false,
                Margin = new Padding(0, 2, 6, 0)
            };
            _txtMessage.KeyDown += TxtMessage_KeyDown;

            _btnSend = new Button
            {
                Text = "Mesaj Gönder",
                Width = 100,
                Height = 25,
                Enabled = false,
                Margin = new Padding(0, 1, 0, 0)
            };
            _btnSend.Click += BtnSend_Click;

            sendBar.Controls.Add(lblTo, 0, 0);
            sendBar.Controls.Add(_cmbRecipient, 1, 0);
            sendBar.Controls.Add(_txtMessage, 2, 0);
            sendBar.Controls.Add(_btnSend, 3, 0);

            grpChat.Controls.Add(_rtbMessages);
            grpChat.Controls.Add(chatTools);
            grpChat.Controls.Add(sendBar);

            // Right: Connected users
            _grpUsers = new GroupBox
            {
                Text = "Bağlı Kullanıcılar (0)",
                Dock = DockStyle.Fill,
                Padding = new Padding(8)
            };

            var lblUserHint = new Label
            {
                Text = "Özel mesaj için çift tıklayın",
                Dock = DockStyle.Top,
                Height = 20
            };

            _lstUsers = new ListBox
            {
                Dock = DockStyle.Fill,
                IntegralHeight = false
            };
            _lstUsers.DoubleClick += LstUsers_DoubleClick;

            _grpUsers.Controls.Add(_lstUsers);
            _grpUsers.Controls.Add(lblUserHint);

            mainSplit.Panel1.Controls.Add(grpChat);
            mainSplit.Panel2.Controls.Add(_grpUsers);

            // Status strip
            var statusStrip = new StatusStrip();
            _lblStatus = new ToolStripStatusLabel("Durum: Bağlı değil");
            statusStrip.Items.Add(_lblStatus);

            Controls.Add(mainSplit);
            Controls.Add(topBar);
            Controls.Add(statusStrip);
        }

        private void WireClientEvents()
        {
            _client.MessageReceived += msg => RunOnUi(() => HandleIncomingMessage(msg));
            _client.ConnectionStateChanged += (connected, info) => RunOnUi(() => UpdateConnectedUiState(connected, info));
            _client.ErrorOccurred += err => RunOnUi(() => AppendSystemLine($"[HATA] {err}"));
            _history.ErrorOccurred += err => RunOnUi(() => AppendSystemLine($"[UYARI] {err}"));
        }

        public void ConfigureDefaults(string host, int port, string username, string room = "#genel")
        {
            _txtIp.Text = host;
            _txtPort.Text = port.ToString();
            _txtUsername.Text = username;
            _cmbRoom.Text = room;
        }

        public async Task ConnectNowAsync()
        {
            if (_client.IsConnected)
                return;

            string host = _txtIp.Text.Trim();
            string username = _txtUsername.Text.Trim();
            string room = _cmbRoom.Text.Trim();

            if (string.IsNullOrWhiteSpace(host))
            {
                MessageBox.Show(
                    "Lütfen sunucu IP adresini girin (ör. 127.0.0.1).",
                    "Eksik IP Adresi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                _txtIp.Focus();
                return;
            }

            if (!int.TryParse(_txtPort.Text.Trim(), out int port) || port < 1 || port > 65535)
            {
                MessageBox.Show(
                    "Lütfen 1 ile 65535 arasında geçerli bir port numarası girin.",
                    "Geçersiz Port",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                _txtPort.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(username))
            {
                MessageBox.Show(
                    "Bağlanmak için bir kullanıcı adı girmelisiniz.",
                    "Eksik Kullanıcı Adı",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);
                _txtUsername.Focus();
                return;
            }

            _btnConnect.Enabled = false;
            _lblStatus.Text = "Durum: Bağlanılıyor...";

            try
            {
                await _client.ConnectAsync(host, port, username, room);
                _txtMessage.Focus();
            }
            catch (TimeoutException ex)
            {
                UpdateConnectedUiState(false, "Bağlantı zaman aşımına uğradı");
                AppendSystemLine($"[HATA] {ex.Message}");
                MessageBox.Show(ex.Message, "Bağlantı Zaman Aşımı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (InvalidOperationException ex)
            {
                UpdateConnectedUiState(false, "Bağlantı reddedildi");
                AppendSystemLine($"[HATA] {ex.Message}");
                MessageBox.Show(ex.Message, "Bağlantı Reddedildi", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            catch (Exception ex)
            {
                UpdateConnectedUiState(false, "Bağlantı başarısız");
                AppendSystemLine($"[HATA] {ex.Message}");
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
                AppendSystemLine($"[HATA] Bağlantı kesilirken hata oluştu: {ex.Message}");
                MessageBox.Show(
                    $"Bağlantı kesilirken hata oluştu:\n{ex.Message}",
                    "Bağlantı Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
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

            if (trimmed.StartsWith("/pm ", StringComparison.OrdinalIgnoreCase) ||
                trimmed.StartsWith("/w ", StringComparison.OrdinalIgnoreCase))
            {
                string[] parts = trimmed.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3)
                {
                    AppendSystemLine("[HATA] Kullanım: /pm <kullanıcı_adı> <mesaj>");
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
            try
            {
                await ConnectNowAsync();
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Bağlantı işlemi sırasında beklenmeyen hata: {ex.Message}");
            }
        }

        private async void BtnDisconnect_Click(object? sender, EventArgs e)
        {
            try
            {
                _btnDisconnect.Enabled = false;
                await DisconnectNowAsync();
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Bağlantı kesme işlemi sırasında beklenmeyen hata: {ex.Message}");
            }
        }

        private async void BtnSwitchRoom_Click(object? sender, EventArgs e)
        {
            if (!_client.IsConnected)
                return;

            string targetRoom = _cmbRoom.Text.Trim();
            if (string.IsNullOrWhiteSpace(targetRoom))
            {
                MessageBox.Show("Lütfen geçmek istediğiniz oda adını girin.", "Eksik Oda Adı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                await _client.ChangeRoomAsync(targetRoom);
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Oda değiştirilemedi: {ex.Message}");
                MessageBox.Show($"Oda değiştirilemedi:\n{ex.Message}", "Oda Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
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
                AppendSystemLine($"[HATA] Mesaj gönderilemedi: {ex.Message}");
                MessageBox.Show($"Mesaj gönderilemedi:\n{ex.Message}", "Gönderim Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LstUsers_DoubleClick(object? sender, EventArgs e)
        {
            try
            {
                if (_lstUsers.SelectedItem is not string entry)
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
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Kullanıcı seçilirken hata oluştu: {ex.Message}");
            }
        }

        private async void BtnSaveHistory_Click(object? sender, EventArgs e)
        {
            try
            {
                using var dialog = new SaveFileDialog
                {
                    Title = "Mesaj Geçmişini Kaydet",
                    Filter = "Metin Dosyası (*.txt)|*.txt|Günlük Dosyası (*.log)|*.log|Tüm Dosyalar (*.*)|*.*",
                    FileName = $"sohbet-gecmisi-{DateTime.Now:yyyyMMdd-HHmmss}.txt"
                };

                if (dialog.ShowDialog(this) != DialogResult.OK)
                    return;

                string title = string.IsNullOrWhiteSpace(_client.Username)
                    ? "Sohbet Mesaj Geçmişi"
                    : $"Sohbet Mesaj Geçmişi ({_client.Username})";

                await _history.ExportToFileAsync(dialog.FileName, title);
                MessageBox.Show("Mesaj geçmişi kaydedildi.", "Bilgi", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Mesaj geçmişi kaydedilemedi: {ex.Message}");
                MessageBox.Show($"Mesaj geçmişi kaydedilemedi:\n{ex.Message}", "Dosya Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ChkAutoSave_CheckedChanged(object? sender, EventArgs e)
        {
            try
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
                        ResetAutoSaveCheckbox();
                        return;
                    }

                    _history.EnableAutoSave(dialog.FileName, $"Otomatik Sohbet Kaydı ({_client.Username})");
                    AppendSystemLine($"[SİSTEM] Otomatik kayıt etkinleştirildi: {dialog.FileName}");
                }
                else
                {
                    _history.DisableAutoSave();
                    AppendSystemLine("[SİSTEM] Otomatik kayıt kapatıldı.");
                }
            }
            catch (Exception ex)
            {
                ResetAutoSaveCheckbox();
                AppendSystemLine($"[HATA] Otomatik kayıt ayarlanamadı: {ex.Message}");
                MessageBox.Show($"Otomatik kayıt başlatılamadı:\n{ex.Message}", "Dosya Hatası", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ResetAutoSaveCheckbox()
        {
            _chkAutoSave.CheckedChanged -= ChkAutoSave_CheckedChanged;
            _chkAutoSave.Checked = false;
            _chkAutoSave.CheckedChanged += ChkAutoSave_CheckedChanged;
        }

        private void HandleIncomingMessage(ChatMessage msg)
        {
            try
            {
                if (msg.Type == MessageType.UserList)
                {
                    UpdateOnlineUsersAndRooms(msg.Users ?? [], msg.Rooms ?? []);
                    return;
                }

                if (msg.Type == MessageType.System && !string.IsNullOrWhiteSpace(msg.Room))
                {
                    _cmbRoom.Text = msg.Room;
                    _lblStatus.Text = $"Durum: Bağlı ({_client.Username} @ {_client.Host}:{_client.Port} | Oda: {msg.Room})";
                }

                string displayLine = msg.ToDisplayLine();
                _history.AddEntry(displayLine);
                _rtbMessages.AppendText(displayLine + Environment.NewLine);
                _rtbMessages.ScrollToCaret();
            }
            catch (Exception ex)
            {
                AppendSystemLine($"[HATA] Gelen mesaj ekrana yazılamadı: {ex.Message}");
            }
        }

        private void UpdateOnlineUsersAndRooms(List<string> users, List<string> rooms)
        {
            _lstUsers.BeginUpdate();
            try
            {
                _lstUsers.Items.Clear();
                foreach (string user in users)
                {
                    _lstUsers.Items.Add(user);
                }
            }
            finally
            {
                _lstUsers.EndUpdate();
            }

            _grpUsers.Text = $"Bağlı Kullanıcılar ({users.Count})";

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
            _txtIp.Enabled = !connected;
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
                _lblStatus.Text = $"Durum: Bağlı ({_client.Username} @ {_client.Host}:{_client.Port} | Oda: {_client.CurrentRoom})";
            }
            else
            {
                _lblStatus.Text = $"Durum: Bağlı değil ({info})";
                _lstUsers.Items.Clear();
                _grpUsers.Text = "Bağlı Kullanıcılar (0)";
                _cmbRecipient.Items.Clear();
                _cmbRecipient.Items.Add(EveryoneTarget);
                _cmbRecipient.SelectedIndex = 0;

                if (!string.IsNullOrWhiteSpace(info) &&
                    info != "Bağlı değil" &&
                    info != "Bağlantı başarısız" &&
                    info != "Bağlantı reddedildi" &&
                    info != "Bağlantı zaman aşımına uğradı")
                {
                    AppendSystemLine($"[SİSTEM] {info}");
                }
            }
        }

        private void AppendSystemLine(string text)
        {
            string line = $"[{DateTime.Now:HH:mm:ss}] {text}";
            _history.AddEntry(line);
            _rtbMessages.AppendText(line + Environment.NewLine);
            _rtbMessages.ScrollToCaret();
        }

        private static string ExtractUsername(string listEntry)
        {
            int idx = listEntry.IndexOf(" (", StringComparison.Ordinal);
            return idx > 0 ? listEntry[..idx].Trim() : listEntry.Trim();
        }

        private async void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (_isClosing || !_client.IsConnected)
                return;

            e.Cancel = true;
            _isClosing = true;
            try
            {
                await DisconnectNowAsync();
            }
            catch
            {
                // Pencere kapanışını engelleme.
            }
            Close();
        }

        private void RunOnUi(Action action)
        {
            if (IsDisposed || !IsHandleCreated)
                return;

            if (InvokeRequired)
            {
                try
                {
                    BeginInvoke(action);
                }
                catch (ObjectDisposedException)
                {
                    // Form kapatıldığı için UI güncellemesi atlandı.
                }
                catch (InvalidOperationException)
                {
                    // Form tanıtıcısı hazır değil veya kapatılıyor.
                }
            }
            else
            {
                action();
            }
        }
    }
}

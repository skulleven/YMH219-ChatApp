using ChatApp.UI;

namespace ChatApp
{
    public partial class Form1 : Form
    {
        private readonly List<ClientWindow> _childWindows = [];
        private TabControl _tabControl = null!;
        private ServerPanel _serverPanel = null!;
        private ClientPanel _clientPanel = null!;
        private ToolStripStatusLabel _lblServerStatus = null!;
        private ToolStripStatusLabel _lblClientStatus = null!;
        private bool _isClosing;

        public ServerPanel ServerPanel => _serverPanel;
        public ClientPanel ClientPanel => _clientPanel;

        public Form1(bool openServerTab = false)
        {
            InitializeComponent();
            InitializeShellLayout();

            if (openServerTab)
            {
                _tabControl.SelectedIndex = 0;
            }
            else
            {
                _tabControl.SelectedIndex = 1;
            }

            FormClosing += Form1_FormClosing;
        }

        private void InitializeShellLayout()
        {
            BackColor = Color.FromArgb(248, 250, 252);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);

            // Top banner
            var headerPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 58,
                BackColor = Color.FromArgb(15, 23, 42),
                Padding = new Padding(16, 8, 16, 8)
            };

            var headerTable = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1
            };
            headerTable.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            headerTable.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            var titleStack = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0)
            };

            var lblTitle = new Label
            {
                Text = "YMH219 ChatApp",
                AutoSize = true,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                Margin = new Padding(0)
            };

            var lblSubtitle = new Label
            {
                Text = "TCP/IP Asenkron Sunucu & İstemci  •  Çoklu Oda  •  Özel Mesaj  •  Geçmiş Kaydı",
                AutoSize = true,
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                Margin = new Padding(0)
            };

            titleStack.Controls.Add(lblTitle);
            titleStack.Controls.Add(lblSubtitle);

            var btnNewClient = new Button
            {
                Text = "+ Yeni İstemci Penceresi",
                AutoSize = true,
                MinimumSize = new Size(175, 34),
                Anchor = AnchorStyles.Right,
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(8, 4, 0, 0)
            };
            btnNewClient.FlatAppearance.BorderSize = 0;
            btnNewClient.Click += BtnNewClient_Click;

            headerTable.Controls.Add(titleStack, 0, 0);
            headerTable.Controls.Add(btnNewClient, 1, 0);
            headerPanel.Controls.Add(headerTable);

            // Main tab control
            _tabControl = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                Padding = new Point(16, 6)
            };

            var tabServer = new TabPage("Sunucu (TCP Listener)")
            {
                BackColor = Color.FromArgb(248, 250, 252)
            };
            _serverPanel = new ServerPanel();
            tabServer.Controls.Add(_serverPanel);

            var tabClient = new TabPage("İstemci (Sohbet)")
            {
                BackColor = Color.FromArgb(248, 250, 252)
            };
            _clientPanel = new ClientPanel();
            tabClient.Controls.Add(_clientPanel);

            _tabControl.TabPages.Add(tabServer);
            _tabControl.TabPages.Add(tabClient);

            // Bottom status strip
            var statusStrip = new StatusStrip
            {
                BackColor = Color.FromArgb(241, 245, 249),
                SizingGrip = true
            };

            _lblServerStatus = new ToolStripStatusLabel("Sunucu: Durduruldu")
            {
                ForeColor = Color.FromArgb(71, 85, 105),
                BorderSides = ToolStripStatusLabelBorderSides.Right,
                Padding = new Padding(4, 0, 12, 0)
            };

            _lblClientStatus = new ToolStripStatusLabel("İstemci: Bağlı değil")
            {
                ForeColor = Color.FromArgb(71, 85, 105),
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 4, 0)
            };

            statusStrip.Items.Add(_lblServerStatus);
            statusStrip.Items.Add(_lblClientStatus);

            _serverPanel.ServerStatusChanged += (running, info) =>
            {
                _lblServerStatus.Text = $"Sunucu: {info}";
                _lblServerStatus.ForeColor = running
                    ? Color.FromArgb(21, 128, 61)
                    : Color.FromArgb(71, 85, 105);
            };

            _clientPanel.ClientStatusChanged += (connected, info) =>
            {
                _lblClientStatus.Text = connected
                    ? $"İstemci: {info}"
                    : $"İstemci: Bağlı değil ({info})";
                _lblClientStatus.ForeColor = connected
                    ? Color.FromArgb(29, 78, 216)
                    : Color.FromArgb(71, 85, 105);
            };

            Controls.Add(_tabControl);
            Controls.Add(headerPanel);
            Controls.Add(statusStrip);
        }

        public void SelectServerTab()
        {
            _tabControl.SelectedIndex = 0;
        }

        public void SelectClientTab()
        {
            _tabControl.SelectedIndex = 1;
        }

        private void BtnNewClient_Click(object? sender, EventArgs e)
        {
            var clientWindow = new ClientWindow();
            clientWindow.FormClosed += (_, _) => _childWindows.Remove(clientWindow);
            _childWindows.Add(clientWindow);
            clientWindow.Show();
        }

        private async void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (_isClosing)
                return;

            if (_clientPanel.IsConnected || _serverPanel.IsServerRunning || _childWindows.Count > 0)
            {
                e.Cancel = true;
                _isClosing = true;

                try
                {
                    foreach (ClientWindow win in _childWindows.ToList())
                    {
                        if (!win.IsDisposed)
                        {
                            if (win.ClientPanel.IsConnected)
                                await win.ClientPanel.DisconnectNowAsync();
                            win.Close();
                        }
                    }

                    if (_clientPanel.IsConnected)
                        await _clientPanel.DisconnectNowAsync();

                    if (_serverPanel.IsServerRunning)
                        await _serverPanel.ShutdownAsync();
                }
                catch
                {
                    // Never block closing on teardown errors.
                }

                Close();
            }
        }
    }
}

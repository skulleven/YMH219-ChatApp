using ChatApp.UI;

namespace ChatApp
{
    public sealed class ClientWindow : Form
    {
        public ClientPanel ClientPanel { get; }

        public ClientWindow(string? defaultUsername = null, string host = "127.0.0.1", int port = 5000, string room = "#genel")
        {
            Text = "YMH219 ChatApp - İstemci";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(960, 620);
            MinimumSize = new Size(860, 520);
            BackColor = Color.FromArgb(248, 250, 252);

            ClientPanel = new ClientPanel { Dock = DockStyle.Fill };
            if (!string.IsNullOrWhiteSpace(defaultUsername))
            {
                ClientPanel.ConfigureDefaults(host, port, defaultUsername, room);
            }

            ClientPanel.ClientStatusChanged += (connected, info) =>
            {
                Text = connected && !string.IsNullOrWhiteSpace(ClientPanel.ConnectedUsername)
                    ? $"YMH219 ChatApp - İstemci ({ClientPanel.ConnectedUsername})"
                    : "YMH219 ChatApp - İstemci";
            };

            Controls.Add(ClientPanel);
            FormClosing += ClientWindow_FormClosing;
        }

        private async void ClientWindow_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (ClientPanel.IsConnected)
            {
                await ClientPanel.DisconnectNowAsync();
            }
        }
    }
}

namespace ChatApp.Models
{
    public sealed class ClientInfo
    {
        public string Id { get; init; } = Guid.NewGuid().ToString("N")[..8];
        public string Username { get; set; } = string.Empty;
        public string IpAddress { get; init; } = string.Empty;
        public int Port { get; init; }
        public string Room { get; set; } = "#genel";
        public DateTime ConnectedAt { get; init; } = DateTime.Now;

        public string EndPointDisplay => $"{IpAddress}:{Port}";
        public string ConnectedAtDisplay => ConnectedAt.ToString("HH:mm:ss");
    }
}

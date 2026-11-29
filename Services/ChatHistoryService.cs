using System.Text;

namespace ChatApp.Services
{
    public sealed class ChatHistoryService
    {
        private readonly object _syncLock = new();
        private readonly List<string> _entries = [];
        private string? _autoSavePath;

        public int EntryCount
        {
            get
            {
                lock (_syncLock)
                    return _entries.Count;
            }
        }

        public bool IsAutoSaveEnabled
        {
            get
            {
                lock (_syncLock)
                    return !string.IsNullOrWhiteSpace(_autoSavePath);
            }
        }

        public string? AutoSavePath
        {
            get
            {
                lock (_syncLock)
                    return _autoSavePath;
            }
        }

        public void AddEntry(string line)
        {
            if (string.IsNullOrWhiteSpace(line))
                return;

            string? pathToAppend;
            lock (_syncLock)
            {
                _entries.Add(line);
                pathToAppend = _autoSavePath;
            }

            if (!string.IsNullOrWhiteSpace(pathToAppend))
            {
                try
                {
                    File.AppendAllText(pathToAppend, line + Environment.NewLine, Encoding.UTF8);
                }
                catch
                {
                    // Auto-save errors should never interrupt live chatting.
                }
            }
        }

        public void Clear()
        {
            lock (_syncLock)
            {
                _entries.Clear();
            }
        }

        public void EnableAutoSave(string filePath, string sessionTitle)
        {
            string header = BuildHeader(sessionTitle);
            List<string> snapshot;
            lock (_syncLock)
            {
                _autoSavePath = filePath;
                snapshot = [.. _entries];
            }

            var sb = new StringBuilder();
            sb.AppendLine(header);
            foreach (string entry in snapshot)
            {
                sb.AppendLine(entry);
            }

            File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);
        }

        public void DisableAutoSave()
        {
            lock (_syncLock)
            {
                _autoSavePath = null;
            }
        }

        public async Task ExportToFileAsync(string filePath, string sessionTitle)
        {
            List<string> snapshot;
            lock (_syncLock)
            {
                snapshot = [.. _entries];
            }

            var sb = new StringBuilder();
            sb.AppendLine(BuildHeader(sessionTitle));
            sb.AppendLine($"Toplam Kayıt: {snapshot.Count}");
            sb.AppendLine(new string('-', 60));
            foreach (string entry in snapshot)
            {
                sb.AppendLine(entry);
            }

            await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8).ConfigureAwait(false);
        }

        private static string BuildHeader(string sessionTitle)
        {
            return $"=== {sessionTitle} | Tarih: {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===";
        }
    }
}

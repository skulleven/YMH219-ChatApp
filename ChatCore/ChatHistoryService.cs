using System.Text;

namespace ChatCore
{
    public sealed class ChatHistoryService
    {
        private readonly object _syncLock = new();
        private readonly List<string> _entries = [];
        private string? _autoSavePath;

        public event Action<string>? ErrorOccurred;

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
                catch (UnauthorizedAccessException ex)
                {
                    ErrorOccurred?.Invoke($"Otomatik kayıt dosyasına yazma izni yok ({pathToAppend}): {ex.Message}");
                }
                catch (DirectoryNotFoundException ex)
                {
                    ErrorOccurred?.Invoke($"Otomatik kayıt klasörü bulunamadı ({pathToAppend}): {ex.Message}");
                }
                catch (IOException ex)
                {
                    ErrorOccurred?.Invoke($"Otomatik kayıt dosyasına yazılamadı ({pathToAppend}): {ex.Message}");
                }
                catch (Exception ex)
                {
                    ErrorOccurred?.Invoke($"Otomatik kayıt sırasında beklenmeyen hata oluştu: {ex.Message}");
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
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("Otomatik kayıt için geçerli bir dosya yolu belirtilmelidir.", nameof(filePath));

            string header = BuildHeader(sessionTitle);
            List<string> snapshot;
            lock (_syncLock)
            {
                snapshot = [.. _entries];
            }

            var sb = new StringBuilder();
            sb.AppendLine(header);
            foreach (string entry in snapshot)
            {
                sb.AppendLine(entry);
            }

            try
            {
                string? directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);

                lock (_syncLock)
                {
                    _autoSavePath = filePath;
                }
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException($"Otomatik kayıt dosyası oluşturulamadı (yazma izni yok): {filePath}", ex);
            }
            catch (DirectoryNotFoundException ex)
            {
                throw new IOException($"Otomatik kayıt klasörü bulunamadı: {filePath}", ex);
            }
            catch (IOException ex)
            {
                throw new IOException($"Otomatik kayıt dosyası yazılamadı ({filePath}): {ex.Message}", ex);
            }
            catch (Exception ex)
            {
                throw new IOException($"Otomatik kayıt başlatılırken beklenmeyen hata oluştu: {ex.Message}", ex);
            }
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
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("Kayıt için geçerli bir dosya yolu belirtilmelidir.", nameof(filePath));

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

            try
            {
                string? directory = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(directory) && !Directory.Exists(directory))
                    Directory.CreateDirectory(directory);

                await File.WriteAllTextAsync(filePath, sb.ToString(), Encoding.UTF8).ConfigureAwait(false);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException($"Dosyaya yazma izni yok: {filePath}", ex);
            }
            catch (DirectoryNotFoundException ex)
            {
                throw new IOException($"Hedef klasör bulunamadı: {filePath}", ex);
            }
            catch (IOException ex)
            {
                throw new IOException($"Dosya yazma hatası ({filePath}): {ex.Message}", ex);
            }
            catch (Exception ex)
            {
                throw new IOException($"Geçmiş dışa aktarılırken beklenmeyen hata oluştu: {ex.Message}", ex);
            }
        }

        private static string BuildHeader(string sessionTitle)
        {
            return $"=== {sessionTitle} | Tarih: {DateTime.Now:yyyy-MM-dd HH:mm:ss} ===";
        }
    }
}

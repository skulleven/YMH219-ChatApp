namespace ChatServerApp
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
            {
                MessageBox.Show(
                    $"Beklenmeyen bir sunucu hatası oluştu:\n{e.Exception.Message}",
                    "Sunucu Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                {
                    MessageBox.Show(
                        $"Kritik sunucu hatası:\n{ex.Message}",
                        "Sunucu Hatası",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            };

            ApplicationConfiguration.Initialize();

            string? configPath = args.Length > 0 && File.Exists(args[0]) ? args[0] : null;
            Application.Run(new ServerForm(configPath));
        }
    }
}

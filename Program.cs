namespace ChatApp
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
            Application.ThreadException += (_, e) =>
            {
                MessageBox.Show(
                    $"Beklenmeyen bir uygulama hatası oluştu:\n{e.Exception.Message}",
                    "Uygulama Hatası",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                if (e.ExceptionObject is Exception ex)
                {
                    MessageBox.Show(
                        $"Kritik hata:\n{ex.Message}",
                        "Uygulama Hatası",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
            };

            ApplicationConfiguration.Initialize();

            bool openServerTab = args.Any(a => a.Equals("--server", StringComparison.OrdinalIgnoreCase));
            Application.Run(new Form1(openServerTab));
        }
    }
}

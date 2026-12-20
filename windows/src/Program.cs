namespace OpenTamilKeyboardWindows;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var mutex = new Mutex(initiallyOwned: true, "OpenTamilKeyboardWindows.SingleInstance", out var isNew);
        if (!isNew)
        {
            MessageBox.Show(
                "Open Tamil Keyboard is already running in the system tray.",
                "Open Tamil Keyboard",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApplicationContext());
    }
}

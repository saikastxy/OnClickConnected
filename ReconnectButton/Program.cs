namespace ReconnectButton;

static class Program
{
    [STAThread]
    static void Main()
    {
        // Prevent multiple instances
        using var mutex = new Mutex(true, @"Local\ReconnectButton_1E4F2A8D", out bool createdNew);
        if (!createdNew)
        {
            MessageBox.Show("一键重连已在运行中。\n\n请查看屏幕右下角系统托盘中的图标。",
                "一键重连", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.Run(new TrayAppContext());
    }
}

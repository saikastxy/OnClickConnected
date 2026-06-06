namespace ReconnectButton;

/// <summary>
/// Minimal file logger — writes timestamped lines to "reconnect.log"
/// next to the exe so we can diagnose what the WinINet API is returning.
/// </summary>
public static class Logger
{
    private static readonly string LogPath =
        Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reconnect.log");

    private static readonly object _lock = new();

    public static void Log(string message)
    {
        try
        {
            string line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}  {message}";
            lock (_lock)
            {
                File.AppendAllText(LogPath, line + Environment.NewLine);
            }
        }
        catch
        {
            // best-effort — never crash the app because of logging
        }
    }
}

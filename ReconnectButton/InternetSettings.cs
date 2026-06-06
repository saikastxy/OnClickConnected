using System.Runtime.InteropServices;

namespace ReconnectButton;

/// <summary>
/// Read/Write the LAN Settings from "Internet Options → Connections → LAN Settings"
/// using the WinINet API (InternetQueryOption / InternetSetOption).
/// </summary>
public static class InternetSettings
{
    // ── WinINet option IDs ──────────────────────────────────────────
    private const int INTERNET_OPTION_PER_CONNECTION_OPTION = 75;
    private const int INTERNET_OPTION_SETTINGS_CHANGED      = 39;
    private const int INTERNET_OPTION_REFRESH               = 37;

    // ── Per-connection sub-option IDs ───────────────────────────────
    private const int INTERNET_PER_CONN_FLAGS         = 1;
    private const int INTERNET_PER_CONN_PROXY_SERVER  = 2;
    private const int INTERNET_PER_CONN_PROXY_BYPASS  = 3;
    private const int INTERNET_PER_CONN_AUTOCONFIG_URL = 4;

    // ── Flag constants ──────────────────────────────────────────────
    public const int PROXY_TYPE_DIRECT         = 0x00000001;
    public const int PROXY_TYPE_PROXY          = 0x00000002;
    public const int PROXY_TYPE_AUTO_PROXY_URL  = 0x00000004;
    public const int PROXY_TYPE_AUTO_DETECT    = 0x00000008;

    // ── Native structs ──────────────────────────────────────────────
    // LayoutKind.Sequential means the CLR uses the same alignment rules
    // as the native Win32 ABI: on x64, IntPtr (8 bytes) is aligned to
    // 8‑byte boundaries, placing the union at offset 8 — matching the
    // native INTERNET_PER_CONN_OPTIONW layout exactly.
    //
    //   offset 0:  dwOption  (int, 4 bytes)
    //   offset 4:  <padding> (4 bytes — alignment for IntPtr)
    //   offset 8:  Value     (IntPtr, 8 bytes — union of DWORD / LPWSTR / FILETIME)
    //   total:     16 bytes

    [StructLayout(LayoutKind.Sequential)]
    private struct INTERNET_PER_CONN_OPTION
    {
        public int     dwOption;
        public IntPtr  Value;      // union: cast to int for DWORD, read/write as pointer for strings
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct INTERNET_PER_CONN_OPTION_LIST
    {
        public int     dwSize;
        public IntPtr  pszConnection;   // LPWSTR — null = default/LAN connection
        public int     dwOptionCount;
        public int     dwOptionError;
        public IntPtr  pOptions;        // pointer to INTERNET_PER_CONN_OPTION array
    }

    // ── P/Invoke declarations ───────────────────────────────────────
    [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool InternetQueryOption(
        IntPtr hInternet,
        int    dwOption,
        ref INTERNET_PER_CONN_OPTION_LIST lpBuffer,
        ref int lpdwBufferLength);

    [DllImport("wininet.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool InternetSetOption(
        IntPtr hInternet,
        int    dwOption,
        ref INTERNET_PER_CONN_OPTION_LIST lpBuffer,
        int    dwBufferLength);

    [DllImport("wininet.dll", SetLastError = true)]
    private static extern bool InternetSetOption(
        IntPtr hInternet,
        int    dwOption,
        IntPtr lpBuffer,
        int    dwBufferLength);

    // ══════════════════════════════════════════════════════════════════
    //  Public API
    // ══════════════════════════════════════════════════════════════════

    /// <summary>
    /// Checks whether <b>only</b> "Automatically detect settings" is checked.
    /// </summary>
    /// <returns>
    /// <c>true</c>  — normal (only auto-detect)<br/>
    /// <c>false</c> — abnormal (proxy / PAC script / all off)<br/>
    /// <c>null</c>  — query failed (API error); caller should NOT change UI state
    /// </returns>
    public static bool? IsAutoDetectOnly()
    {
        int flags = QueryIntOption(INTERNET_PER_CONN_FLAGS);
        if (flags < 0)
        {
            Logger.Log("IsAutoDetectOnly: QueryIntOption(FLAGS) failed");
            return null;                     // transient API failure → don't know
        }

        bool hasAutoDetect   = (flags & PROXY_TYPE_AUTO_DETECT)    != 0;
        bool hasProxy        = (flags & PROXY_TYPE_PROXY)          != 0;
        bool hasAutoProxyUrl = (flags & PROXY_TYPE_AUTO_PROXY_URL) != 0;

        if (!hasAutoDetect || hasProxy || hasAutoProxyUrl)
        {
            Logger.Log($"IsAutoDetectOnly: ABNORMAL flags=0x{flags:X8} "
                + $"(autoDetect={hasAutoDetect}, proxy={hasProxy}, pac={hasAutoProxyUrl})");
            return false;
        }

        string autoConfigUrl = QueryStringOption(INTERNET_PER_CONN_AUTOCONFIG_URL);
        if (!string.IsNullOrEmpty(autoConfigUrl))
        {
            Logger.Log($"IsAutoDetectOnly: ABNORMAL autoConfigUrl='{autoConfigUrl}'");
            return false;
        }

        string proxyServer = QueryStringOption(INTERNET_PER_CONN_PROXY_SERVER);
        if (!string.IsNullOrEmpty(proxyServer))
        {
            Logger.Log($"IsAutoDetectOnly: ABNORMAL proxyServer='{proxyServer}'");
            return false;
        }

        // QueryStringOption returns "" on API failure too, but that would
        // pass the IsNullOrEmpty check above.  The flags check is the
        // critical discriminator — if flags are correct, we treat it as
        // normal even if the string queries happen to fail.
        return true;
    }

    /// <summary>
    /// Reset LAN settings so that <b>only</b> "Automatically detect settings" is enabled.
    /// Returns <c>true</c> on success.
    /// </summary>
    public static bool ResetToAutoDetect()
    {
        // 1. Flags → PROXY_TYPE_AUTO_DETECT
        if (!SetIntOption(INTERNET_PER_CONN_FLAGS, PROXY_TYPE_AUTO_DETECT))
        {
            Logger.Log("ResetToAutoDetect: SetIntOption(FLAGS) FAILED");
            return false;
        }

        // 2–4. Clear string options (NULL pointer = clear)
        if (!SetStringOption(INTERNET_PER_CONN_AUTOCONFIG_URL, null))
        {
            Logger.Log("ResetToAutoDetect: SetStringOption(AUTOCONFIG_URL) FAILED");
            return false;
        }
        if (!SetStringOption(INTERNET_PER_CONN_PROXY_SERVER, null))
        {
            Logger.Log("ResetToAutoDetect: SetStringOption(PROXY_SERVER) FAILED");
            return false;
        }
        if (!SetStringOption(INTERNET_PER_CONN_PROXY_BYPASS, null))
        {
            Logger.Log("ResetToAutoDetect: SetStringOption(PROXY_BYPASS) FAILED");
            return false;
        }

        // 5. Broadcast change to all running applications
        InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
        InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH,          IntPtr.Zero, 0);

        Logger.Log("ResetToAutoDetect: OK");
        return true;
    }

    // ══════════════════════════════════════════════════════════════════
    //  Private helpers — query (with retry)
    // ══════════════════════════════════════════════════════════════════

    private static int QueryIntOption(int optionId)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var option = new INTERNET_PER_CONN_OPTION { dwOption = optionId, Value = IntPtr.Zero };

                IntPtr pOption = Marshal.AllocHGlobal(Marshal.SizeOf<INTERNET_PER_CONN_OPTION>());
                Marshal.StructureToPtr(option, pOption, false);

                var list = new INTERNET_PER_CONN_OPTION_LIST
                {
                    dwSize        = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>(),
                    pszConnection = IntPtr.Zero,
                    dwOptionCount = 1,
                    pOptions      = pOption,
                };

                int bufSize = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>();

                if (InternetQueryOption(IntPtr.Zero, INTERNET_OPTION_PER_CONNECTION_OPTION,
                        ref list, ref bufSize))
                {
                    option = Marshal.PtrToStructure<INTERNET_PER_CONN_OPTION>(pOption);
                    Marshal.FreeHGlobal(pOption);
                    return option.Value.ToInt32();
                }

                // Failed — log and retry
                int winErr = Marshal.GetLastWin32Error();
                Logger.Log($"QueryIntOption({optionId}) attempt {attempt}: error {winErr}");
                Marshal.FreeHGlobal(pOption);
            }
            catch (Exception ex)
            {
                Logger.Log($"QueryIntOption({optionId}) attempt {attempt}: exception {ex.Message}");
            }

            if (attempt < 2)
                Thread.Sleep(200);          // wait before retry
        }

        Logger.Log($"QueryIntOption({optionId}): ALL 3 RETRIES FAILED");
        return -1;
    }

    private static string QueryStringOption(int optionId)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                const int bufChars = 2048;
                IntPtr pStrBuf = Marshal.AllocHGlobal(bufChars * 2);  // UTF-16
                Marshal.WriteInt16(pStrBuf, 0);  // \0 at start: guards against stale heap data
                                                  // if the API doesn't touch the buffer.

                var option = new INTERNET_PER_CONN_OPTION { dwOption = optionId, Value = pStrBuf };

                IntPtr pOption = Marshal.AllocHGlobal(Marshal.SizeOf<INTERNET_PER_CONN_OPTION>());
                Marshal.StructureToPtr(option, pOption, false);

                var list = new INTERNET_PER_CONN_OPTION_LIST
                {
                    dwSize        = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>(),
                    pszConnection = IntPtr.Zero,
                    dwOptionCount = 1,
                    pOptions      = pOption,
                };

                int bufSize = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>();

                if (InternetQueryOption(IntPtr.Zero, INTERNET_OPTION_PER_CONNECTION_OPTION,
                        ref list, ref bufSize))
                {
                    string result = Marshal.PtrToStringUni(pStrBuf) ?? string.Empty;
                    Marshal.FreeHGlobal(pStrBuf);
                    Marshal.FreeHGlobal(pOption);
                    return result;
                }

                int winErr = Marshal.GetLastWin32Error();
                Logger.Log($"QueryStringOption({optionId}) attempt {attempt}: error {winErr}");
                Marshal.FreeHGlobal(pStrBuf);
                Marshal.FreeHGlobal(pOption);
            }
            catch (Exception ex)
            {
                Logger.Log($"QueryStringOption({optionId}) attempt {attempt}: exception {ex.Message}");
            }

            if (attempt < 1)
                Thread.Sleep(200);
        }

        Logger.Log($"QueryStringOption({optionId}): RETRIES FAILED");
        return string.Empty;       // treat as "not set" so flags check still works
    }

    // ══════════════════════════════════════════════════════════════════
    //  Private helpers — set (with retry)
    // ══════════════════════════════════════════════════════════════════

    private static bool SetIntOption(int optionId, int value)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var option = new INTERNET_PER_CONN_OPTION
                {
                    dwOption = optionId,
                    Value    = (IntPtr)value
                };

                IntPtr pOption = Marshal.AllocHGlobal(Marshal.SizeOf<INTERNET_PER_CONN_OPTION>());
                Marshal.StructureToPtr(option, pOption, false);

                var list = new INTERNET_PER_CONN_OPTION_LIST
                {
                    dwSize        = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>(),
                    pszConnection = IntPtr.Zero,
                    dwOptionCount = 1,
                    pOptions      = pOption,
                };

                int bufSize = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>();

                if (InternetSetOption(IntPtr.Zero, INTERNET_OPTION_PER_CONNECTION_OPTION,
                        ref list, bufSize))
                {
                    Marshal.FreeHGlobal(pOption);
                    return true;
                }

                int winErr = Marshal.GetLastWin32Error();
                Logger.Log($"SetIntOption({optionId}) attempt {attempt}: error {winErr}");
                Marshal.FreeHGlobal(pOption);
            }
            catch (Exception ex)
            {
                Logger.Log($"SetIntOption({optionId}) attempt {attempt}: exception {ex.Message}");
            }

            if (attempt < 2)
                Thread.Sleep(200);
        }

        Logger.Log($"SetIntOption({optionId}): ALL 3 RETRIES FAILED");
        return false;
    }

    private static bool SetStringOption(int optionId, string? value)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                IntPtr pStr = value != null ? Marshal.StringToHGlobalUni(value) : IntPtr.Zero;

                var option = new INTERNET_PER_CONN_OPTION { dwOption = optionId, Value = pStr };

                IntPtr pOption = Marshal.AllocHGlobal(Marshal.SizeOf<INTERNET_PER_CONN_OPTION>());
                Marshal.StructureToPtr(option, pOption, false);

                var list = new INTERNET_PER_CONN_OPTION_LIST
                {
                    dwSize        = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>(),
                    pszConnection = IntPtr.Zero,
                    dwOptionCount = 1,
                    pOptions      = pOption,
                };

                int bufSize = Marshal.SizeOf<INTERNET_PER_CONN_OPTION_LIST>();

                if (InternetSetOption(IntPtr.Zero, INTERNET_OPTION_PER_CONNECTION_OPTION,
                        ref list, bufSize))
                {
                    Marshal.FreeHGlobal(pOption);
                    if (pStr != IntPtr.Zero)
                        Marshal.FreeHGlobal(pStr);
                    return true;
                }

                int winErr = Marshal.GetLastWin32Error();
                Logger.Log($"SetStringOption({optionId}) attempt {attempt}: error {winErr}");
                Marshal.FreeHGlobal(pOption);
                if (pStr != IntPtr.Zero)
                    Marshal.FreeHGlobal(pStr);
            }
            catch (Exception ex)
            {
                Logger.Log($"SetStringOption({optionId}) attempt {attempt}: exception {ex.Message}");
            }

            if (attempt < 2)
                Thread.Sleep(200);
        }

        Logger.Log($"SetStringOption({optionId}): ALL 3 RETRIES FAILED");
        return false;
    }
}

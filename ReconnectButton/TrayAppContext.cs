using System.Drawing.Drawing2D;

namespace ReconnectButton;

/// <summary>
/// Application context that owns the system-tray NotifyIcon and the popup StatusPanel.
/// Polls the LAN settings every 2 s and notifies the user when a proxy/pac change is detected.
/// </summary>
public sealed class TrayAppContext : ApplicationContext
{
    private readonly NotifyIcon              _notifyIcon;
    private readonly System.Windows.Forms.Timer _pollTimer;
    private readonly Bitmap                  _iconBitmap;   // kept alive for HICON
    private          StatusPanel?            _statusPanel;

    private bool   _lastIsNormal       = true;
    private int    _consecutiveFailures = 0;

    public TrayAppContext()
    {
        // ── Tray icon (created from scratch via GDI+) ───────────────
        _iconBitmap = DrawIconBitmap();
        _notifyIcon = new NotifyIcon
        {
            Icon    = Icon.FromHandle(_iconBitmap.GetHicon()),
            Text    = "一键重连 — 网络配置监测",
            Visible = true,
        };
        _notifyIcon.MouseClick += OnTrayClick;

        // ── Right-click context menu ────────────────────────────────
        var menu = new ContextMenuStrip();
        menu.Items.Add("显示状态面板", null, (_, _) => ShowPanel());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => ExitApp());
        _notifyIcon.ContextMenuStrip = menu;

        // ── 2‑second polling timer ──────────────────────────────────
        _pollTimer = new System.Windows.Forms.Timer { Interval = 2000 };
        _pollTimer.Tick += (_, _) => PollStatus();
        _pollTimer.Start();

        // Initial check immediately (don't wait 2 s)
        PollStatus();
    }

    // ══════════════════════════════════════════════════════════════════
    //  Tray icon drawing (32×32)
    // ══════════════════════════════════════════════════════════════════

    private static Bitmap DrawIconBitmap()
    {
        var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;

        // Teal background circle
        using var bg = new SolidBrush(Color.FromArgb(0, 150, 136));
        g.FillEllipse(bg, 2, 2, 28, 28);

        // Two connected nodes (simple network icon)
        using var dot = new SolidBrush(Color.White);
        g.FillEllipse(dot, 9, 10, 6, 6);    // top-left node
        g.FillEllipse(dot, 17, 16, 6, 6);   // bottom-right node

        using var pen = new Pen(Color.White, 2.2f);
        pen.StartCap = LineCap.Round;
        pen.EndCap   = LineCap.Round;
        g.DrawLine(pen, 13, 13, 19, 19);    // connecting line

        return bmp;
    }

    // ══════════════════════════════════════════════════════════════════
    //  Status polling
    // ══════════════════════════════════════════════════════════════════

    private void PollStatus()
    {
        bool? result = InternetSettings.IsAutoDetectOnly();

        // null = WinINet API query failed — never flip UI state on a
        // transient failure.  The flags didn't actually change.
        if (result == null)
        {
            _consecutiveFailures++;
            return;
        }

        _consecutiveFailures = 0;
        bool isNormal = result.Value;

        if (isNormal != _lastIsNormal)
        {
            _lastIsNormal = isNormal;

            // Live-update the panel if it's currently open
            _statusPanel?.UpdateStatus(isNormal);

            if (!isNormal)
            {
                _notifyIcon.ShowBalloonTip(4000, "网络配置变更",
                    "检测到代理或脚本配置已变更。\n点击托盘图标恢复默认设置。",
                    ToolTipIcon.Warning);
            }
        }
    }

    // ══════════════════════════════════════════════════════════════════
    //  Panel show / hide
    // ══════════════════════════════════════════════════════════════════

    private void OnTrayClick(object? _, MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
            TogglePanel();
    }

    private void TogglePanel()
    {
        if (_statusPanel is { Visible: true })
            _statusPanel.Hide();
        else
            ShowPanel();
    }

    private void ShowPanel()
    {
        if (_statusPanel is null || _statusPanel.IsDisposed)
        {
            _statusPanel = new StatusPanel();
            _statusPanel.ReconnectRequested += OnReconnect;
        }

        _statusPanel.UpdateStatus(_lastIsNormal);
        _statusPanel.PositionNearTray();
        _statusPanel.Show();
        _statusPanel.Activate();
    }

    // ══════════════════════════════════════════════════════════════════
    //  Reconnect action
    // ══════════════════════════════════════════════════════════════════

    private void OnReconnect(object? _, EventArgs __)
    {
        bool ok = InternetSettings.ResetToAutoDetect();
        if (ok)
        {
            _lastIsNormal = true;
            _statusPanel?.UpdateStatus(true);
        }
        else
        {
            MessageBox.Show("恢复默认设置失败，请尝试手动修改。\n\n"
                + "路径：控制面板 → Internet 选项 → 连接 → 局域网设置",
                "操作失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    // ══════════════════════════════════════════════════════════════════
    //  Cleanup
    // ══════════════════════════════════════════════════════════════════

    private void ExitApp()
    {
        _pollTimer.Stop();
        _pollTimer.Dispose();
        _statusPanel?.Close();
        _statusPanel?.Dispose();
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _iconBitmap.Dispose();
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _pollTimer?.Dispose();
            _statusPanel?.Dispose();
            _notifyIcon?.Dispose();
            _iconBitmap?.Dispose();
        }
        base.Dispose(disposing);
    }
}

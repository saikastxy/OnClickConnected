using System.Drawing.Drawing2D;

namespace ReconnectButton;

/// <summary>
/// Borderless popup panel shown near the system tray.
/// Displays connection status and (when abnormal) a "Reconnect" button.
/// Auto-hides when the user clicks away (deactivate).
/// </summary>
public sealed class StatusPanel : Form
{
    public event EventHandler? ReconnectRequested;

    // ── Controls ────────────────────────────────────────────────────
    private readonly Panel  _dot;
    private readonly Label  _lblStatus;
    private readonly Label  _lblSub;
    private readonly Button _btnReconnect;

    private bool _isNormal = true;

    // ── DPI-relative size constants ──────────────────────────────────
    private const int NormalWidth  = 220;
    private const int NormalHeight = 62;
    private const int AlertHeight  = 118;
    private const int CornerRadius = 10;

    public StatusPanel()
    {
        // ── Form properties ─────────────────────────────────────────
        FormBorderStyle  = FormBorderStyle.None;
        ShowInTaskbar    = false;
        TopMost          = true;
        StartPosition    = FormStartPosition.Manual;
        BackColor        = Color.White;
        AutoScaleMode    = AutoScaleMode.Dpi;
        Size             = new Size(NormalWidth, NormalHeight);

        // ── Green/red dot ───────────────────────────────────────────
        _dot = new Panel
        {
            Size     = new Size(12, 12),
            Location = new Point(14, 18),
        };
        _dot.Paint += PaintDot;

        // ── Status label ────────────────────────────────────────────
        _lblStatus = new Label
        {
            Font      = new Font("Microsoft YaHei UI", 11f, FontStyle.Bold),
            ForeColor = Color.FromArgb(50, 50, 50),
            Location  = new Point(32, 13),
            AutoSize  = true,
            Text      = "网络正常",
        };

        // ── Subtitle label ──────────────────────────────────────────
        _lblSub = new Label
        {
            Font      = new Font("Microsoft YaHei UI", 8f),
            ForeColor = Color.FromArgb(140, 140, 140),
            Location  = new Point(32, 34),
            AutoSize  = true,
            Text      = "仅自动检测设置",
        };

        // ── Reconnect button ────────────────────────────────────────
        _btnReconnect = new Button
        {
            Text       = "一键重连",
            FlatStyle  = FlatStyle.Flat,
            Size       = new Size(186, 36),
            Location   = new Point(17, 68),
            Font       = new Font("Microsoft YaHei UI", 10f, FontStyle.Bold),
            BackColor  = Color.FromArgb(229, 57, 53),   // red
            ForeColor  = Color.White,
            Cursor     = Cursors.Hand,
            Visible    = false,
        };
        _btnReconnect.FlatAppearance.BorderSize = 0;
        _btnReconnect.Click += (_, _) => ReconnectRequested?.Invoke(this, EventArgs.Empty);

        // ── Add controls ────────────────────────────────────────────
        Controls.Add(_dot);
        Controls.Add(_lblStatus);
        Controls.Add(_lblSub);
        Controls.Add(_btnReconnect);

        // ── Events ──────────────────────────────────────────────────
        Deactivate += (_, _) => Hide();          // auto-hide on click-away
        KeyDown    += (_, e) => { if (e.KeyCode == Keys.Escape) Hide(); };
        Paint      += OnPaintBorder;
        Resize     += (_, _) => UpdateRegion();
    }

    // ══════════════════════════════════════════════════════════════════
    //  Public
    // ══════════════════════════════════════════════════════════════════

    /// <summary>Switch the panel between "normal" and "abnormal" states.</summary>
    public void UpdateStatus(bool isNormal)
    {
        _isNormal = isNormal;

        if (isNormal)
        {
            _lblStatus.Text   = "网络正常";
            _lblSub.Text      = "仅自动检测设置";
            _btnReconnect.Visible = false;
            Size = new Size(NormalWidth, NormalHeight);
        }
        else
        {
            _lblStatus.Text   = "网络异常";
            _lblSub.Text      = "检测到代理或脚本配置变更";
            _btnReconnect.Visible = true;
            Size = new Size(NormalWidth, AlertHeight);
        }

        _dot.Invalidate();
    }

    /// <summary>Place the panel just above the system tray (bottom-right of the working area).</summary>
    public void PositionNearTray()
    {
        var bounds  = Screen.PrimaryScreen!.Bounds;
        var work    = Screen.PrimaryScreen.WorkingArea;
        int margin  = 8;
        int taskbarH = bounds.Height - work.Height;

        // If taskbar is at the bottom, sit just above it; otherwise right-bottom of work area
        if (taskbarH > 0 && work.Bottom < bounds.Bottom)
            Location = new Point(work.Right  - Width  - margin,
                                 work.Bottom - Height - margin);
        else
            Location = new Point(work.Right  - Width  - margin,
                                 work.Bottom - Height - margin);
    }

    // ══════════════════════════════════════════════════════════════════
    //  Painting
    // ══════════════════════════════════════════════════════════════════

    private void PaintDot(object? _, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        Color c = _isNormal ? Color.FromArgb(76, 175, 80)   // green
                            : Color.FromArgb(244, 67, 54);  // red
        using var brush = new SolidBrush(c);
        e.Graphics.FillEllipse(brush, 0, 0, 11, 11);
    }

    private void OnPaintBorder(object? _, PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(Color.FromArgb(210, 210, 210), 1f);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        using var path = RoundedRect(rect, CornerRadius);
        e.Graphics.DrawPath(pen, path);
    }

    private void UpdateRegion()
    {
        var rect = new Rectangle(0, 0, Width, Height);
        Region?.Dispose();
        Region = new Region(RoundedRect(rect, CornerRadius + 1));
    }

    private static GraphicsPath RoundedRect(Rectangle r, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(r.X,             r.Y,              d, d, 180, 90);
        path.AddArc(r.Right - d - 1, r.Y,              d, d, 270, 90);
        path.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0,   90);
        path.AddArc(r.X,             r.Bottom - d - 1, d, d, 90,  90);
        path.CloseFigure();
        return path;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _dot.Dispose();
            _lblStatus.Dispose();
            _lblSub.Dispose();
            _btnReconnect.Dispose();
        }
        base.Dispose(disposing);
    }
}

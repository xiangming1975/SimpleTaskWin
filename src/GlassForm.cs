using System.Drawing.Drawing2D;

namespace SimpleTaskWin;

/// <summary>
/// Base dialog. Opaque rounded surface (child controls stay crisp); glass blur is
/// reserved for the main widget and TrayWindow which are fully GDI+ painted.
/// </summary>
public class GlassForm : Form
{
    /// <summary>When true, the form leaves its background transparent so the DWM
    /// acrylic backdrop shows through. All text must then be drawn with GDI+.</summary>
    protected virtual bool UseGlass => false;

    public GlassForm()
    {
        BackColor = Theme.PanelBg;
        ForeColor = Theme.Text;
        Font = Theme.UiFont(10f);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Native.EnableDarkMode(Handle);
        Native.RoundCorners(Handle);
        if (UseGlass)
            Native.SetAccent(Handle, Native.ACCENT_ENABLE_ACRYLICBLURBEHIND, Theme.GlassTint);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (UseGlass)
        {
            // leave alpha=0: compositor shows blur+tint behind
            return;
        }
        base.OnPaintBackground(e);
    }
}

/// <summary>Rounded clickable bar (used as "+ add task" footer).</summary>
public class RoundedBox : Control
{
    static readonly StringFormat Sf = new(StringFormat.GenericTypographic);
    readonly Action _onClick;
    bool _hover;

    public RoundedBox(string text, Action onClick)
    {
        Text = text;
        _onClick = onClick;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnClick(EventArgs e) { _onClick(); base.OnClick(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        if (!Theme.GlassActive) using (var b = new SolidBrush(Theme.PanelBg)) g.FillRectangle(b, ClientRectangle);
        using var path = Rounded(ClientRectangle, 8);
        using (var b = new SolidBrush(Color.FromArgb(_hover ? 160 : 90, Theme.BoxBg))) g.FillPath(b, path);
        var sz = g.MeasureString(Text, Font, PointF.Empty, Sf);
        using var tb = new SolidBrush(Theme.TextDim);
        g.DrawString(Text, Font, tb,
            (Width - sz.Width) / 2f, (Height - sz.Height) / 2f, Sf);
    }

    public static GraphicsPath Rounded(Rectangle r, int rad)
    {
        var p = new GraphicsPath();
        int d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

/// <summary>Borderless-window resize + edge hit testing helper.</summary>
public static class DragResizeHelper
{
    public const int WM_NCHITTEST = 0x84;
    const int HTCLIENT = 1, HTLEFT = 10, HTRIGHT = 11, HTTOP = 12, HTTOPLEFT = 13,
              HTTOPRIGHT = 14, HTBOTTOM = 15, HTBOTTOMLEFT = 16, HTBOTTOMRIGHT = 17;

    /// <summary>Call from Form.WndProc. Returns true when the message was handled.</summary>
    public static bool Handle(Form f, ref Message m)
    {
        if (m.Msg != WM_NCHITTEST) return false;
        if (f.WindowState != FormWindowState.Normal) return false;
        // lParam is in physical screen coords; map into client coords
        int x = (short)(m.LParam.ToInt64() & 0xFFFF);
        int y = (short)((m.LParam.ToInt64() >> 16) & 0xFFFF);
        var pt = f.PointToClient(new Point(x, y));
        var c = f.ClientSize;
        int edge = 6;
        bool l = pt.X <= edge, r = pt.X >= c.Width - edge, t = pt.Y <= edge, b = pt.Y >= c.Height - edge;
        int hit = (l, r, t, b) switch
        {
            (true, false, true, false) => HTTOPLEFT,
            (false, true, true, false) => HTTOPRIGHT,
            (true, false, false, true) => HTBOTTOMLEFT,
            (false, true, false, true) => HTBOTTOMRIGHT,
            (true, _, false, false) => HTLEFT,
            (false, true, false, false) => HTRIGHT,
            (_, _, true, false) => HTTOP,
            (_, _, false, true) => HTBOTTOM,
            _ => HTCLIENT
        };
        if (hit != HTCLIENT) { m.Result = (IntPtr)hit; return true; }
        return false;
    }
}

namespace SimpleTaskWin;

/// <summary>Dark/light palette shared by all surfaces.</summary>
public static class Theme
{
    public static bool Dark => Config.I.Theme switch
    {
        ThemeMode.Dark => true,
        ThemeMode.Light => false,
        _ => AppConfig.SystemPrefersDark()
    };

    // Text
    public static Color Text => Dark ? Color.FromArgb(235, 235, 235) : Color.FromArgb(30, 30, 32);
    public static Color TextDim => Dark ? Color.FromArgb(150, 150, 155) : Color.FromArgb(110, 110, 118);
    public static Color TextDone => Dark ? Color.FromArgb(120, 120, 126) : Color.FromArgb(150, 150, 156);

    // Accents
    public static Color Accent => Dark ? Color.FromArgb(120, 190, 255) : Color.FromArgb(0, 100, 200);
    // 1px frame ring around the widget (must be opaque: Form.BackColor rejects alpha)
    public static Color Border => Dark ? Color.FromArgb(255, 72, 76, 90) : Color.FromArgb(255, 202, 208, 220);
    public static Color Overdue => Dark ? Color.FromArgb(255, 110, 110) : Color.FromArgb(200, 40, 40);
    public static Color DueSoon => Dark ? Color.FromArgb(255, 190, 110) : Color.FromArgb(190, 120, 0);
    public static Color Selection => Dark ? Color.FromArgb(70, 70, 80) : Color.FromArgb(215, 225, 240);
    public static Color HoverBg => Dark ? Color.FromArgb(52, 52, 60) : Color.FromArgb(235, 238, 245);
    public static Color PanelBg => Dark ? Color.FromArgb(32, 32, 36) : Color.FromArgb(245, 245, 248);
    public static Color BoxBg => Dark ? Color.FromArgb(45, 45, 52) : Color.FromArgb(255, 255, 255);

    // Acrylic tint (for ACCENT_POLICY / backdrop blend); alpha follows user glass opacity
    public static Color GlassTint => WithAlpha(Config.I.GlassOpacity);

    /// <summary>False when Effect=None: custom-painted surfaces must fill PanelBg
    /// instead of staying transparent (alpha=0 composites to black without a backdrop).</summary>
    public static bool GlassActive = true;

    /// <summary>Blend the configured text opacity into a color (for glass-painted text).</summary>
    public static Color TextAlpha(Color baseColor) =>
        Color.FromArgb(baseColor.A * Config.I.TextOpacity / 100, baseColor);

    public static Color WithAlpha(int percent) => Dark
        ? Color.FromArgb(Math.Clamp(percent, 0, 100) * 255 / 100, 18, 18, 24)
        : Color.FromArgb(Math.Clamp(percent, 0, 100) * 255 / 100, 246, 247, 250);

    public static Font UiFont(float pt, bool bold = false) =>
        new("Segoe UI", pt, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Point);
}

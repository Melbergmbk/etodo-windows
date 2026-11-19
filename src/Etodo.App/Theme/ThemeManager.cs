using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace Etodo.App.Theme;

/// Açık/koyu tema ve vurgu rengi Windows ayarlarından okunur; ayar değişince renkler anında güncellenir.
public static class ThemeManager
{
    public static bool IsDark { get; private set; }
    public static event Action? Changed;

    private static readonly Color LightAccentFallback = Color.FromRgb(0x00, 0x67, 0xC0);
    private static readonly Color DarkAccentFallback = Color.FromRgb(0x4C, 0xC2, 0xFF);

    public static void Follow(Application app)
    {
        ApplySystem(app);
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color or UserPreferenceCategory.VisualStyle)
                app.Dispatcher.Invoke(() => ApplySystem(app));
        };
    }

    private static void ApplySystem(Application app)
    {
        var dark = ReadDword(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme") == 0;
        Apply(app, dark, ReadAccent(dark));
    }

    /// Ekran görüntüsü kipinde sabit renklerle çağrılır (sistem ayarından bağımsız).
    public static void Apply(Application app, bool dark, Color? accent = null)
    {
        IsDark = dark;
        var a = accent ?? (dark ? DarkAccentFallback : LightAccentFallback);
        var r = app.Resources;
        void Set(string key, Color light, Color darkColor)
        {
            var b = new SolidColorBrush(dark ? darkColor : light);
            b.Freeze();
            r[key] = b;
        }
        static Color C(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

        Set("Brush.Accent", a, a);
        Set("Brush.AccentHover", Blend(a, Colors.White, 0.1), Blend(a, Colors.Black, 0.1));
        Set("Brush.AccentPressed", Blend(a, Colors.White, 0.2), Blend(a, Colors.Black, 0.2));
        Set("Brush.OnAccent", Colors.White, Colors.Black);
        Set("Brush.AccentText", Blend(a, Colors.Black, 0.1), a);
        Set("Brush.AccentSoft", Color.FromArgb(0x1F, a.R, a.G, a.B), Color.FromArgb(0x2E, a.R, a.G, a.B));
        Set("Brush.Text", C(0xFF1B1B1B), C(0xFFF3F3F3));
        Set("Brush.SubText", C(0xFF5F5F5F), C(0xFFB0B0B0));
        Set("Brush.Tertiary", C(0xFF8A8A8A), C(0xFF858585));
        Set("Brush.Glass", C(0xA6FFFFFF), C(0x0FFFFFFF));
        Set("Brush.GlassStrong", C(0xE6FFFFFF), C(0x1AFFFFFF));
        Set("Brush.GlassStroke", C(0x17000000), C(0x17FFFFFF));
        Set("Brush.Divider", C(0x12000000), C(0x14FFFFFF));
        Set("Brush.Hover", C(0x0D000000), C(0x12FFFFFF));
        Set("Brush.Pressed", C(0x17000000), C(0x0AFFFFFF));
        Set("Brush.TabTrack", C(0x0F000000), C(0x14000000));
        Set("Brush.TabSelected", C(0xFFFFFFFF), C(0x26FFFFFF));
        Set("Brush.WindowFallback", C(0xFFF3F3F3), C(0xFF202020));
        Set("Brush.Success", C(0xFF0F7B0F), C(0xFF6CCB5F));
        Set("Brush.Warning", C(0xFF9D5D00), C(0xFFFCE100));
        Set("Brush.WarningSoft", C(0x1FF7B500), C(0x24FCE100));
        Set("Brush.Danger", C(0xFFC42B1C), C(0xFFFF99A4));
        Set("Brush.DangerSoft", C(0x14C42B1C), C(0x1FFF99A4));
        Set("Brush.ToastBack", C(0xF7FFFFFF), C(0xF22C2C2C));
        Changed?.Invoke();
    }

    private static Color Blend(Color from, Color to, double t) => Color.FromRgb(
        (byte)(from.R + (to.R - from.R) * t), (byte)(from.G + (to.G - from.G) * t), (byte)(from.B + (to.B - from.B) * t));

    private static int? ReadDword(string path, string name)
    {
        try { using var key = Registry.CurrentUser.OpenSubKey(path); return key?.GetValue(name) as int?; }
        catch (Exception) { return null; }
    }

    /// AccentPalette 8 renk × RGBA; açık temada koyu ton (4), koyu temada açık ton (1) — Windows'un kendi düğmeleri gibi.
    private static Color? ReadAccent(bool dark)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent");
            if (key?.GetValue("AccentPalette") is not byte[] { Length: >= 32 } p) return null;
            var i = (dark ? 1 : 4) * 4;
            return Color.FromRgb(p[i], p[i + 1], p[i + 2]);
        }
        catch (Exception) { return null; }
    }
}

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shell;
using Etodo.App.Theme;

namespace Etodo.App.Shell;

/// Buzlu cam pencere: Windows 11'de (22H2+) Mica, Windows 10'da temaya uygun düz zemin.
public class GlassWindow : Window
{
    public static readonly DependencyProperty CaptionContentProperty = DependencyProperty.Register(
        nameof(CaptionContent), typeof(object), typeof(GlassWindow));

    /// Başlık çubuğunda Windows düğmelerinin solunda duran içerik (Ayarlar dişlisi, yeni sürüm rozeti).
    public object? CaptionContent
    {
        get => GetValue(CaptionContentProperty);
        set => SetValue(CaptionContentProperty, value);
    }

    /// Ekran görüntüsü kipinde Mica yerine düz zemin (yazılımla çizilen görüntüde Mica görünmez).
    public bool ForceFallback { get; init; }

    private bool _mica;

    public GlassWindow()
    {
        // Türetilen pencereler (MainWindow) örtük stili kendiliğinden almaz.
        SetResourceReference(StyleProperty, typeof(GlassWindow));
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 34,
            GlassFrameThickness = new Thickness(-1),
            ResizeBorderThickness = new Thickness(6),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
        SetResourceReference(BackgroundProperty, "Brush.WindowFallback");
        ThemeManager.Changed += OnThemeChanged;
        Closed += (_, _) => ThemeManager.Changed -= OnThemeChanged;
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (GetTemplateChild("PART_Minimize") is Button min) min.Click += (_, _) => SystemCommands.MinimizeWindow(this);
        if (GetTemplateChild("PART_Maximize") is Button max)
            max.Click += (_, _) =>
            {
                if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this);
                else SystemCommands.MaximizeWindow(this);
            };
        if (GetTemplateChild("PART_Close") is Button close) close.Click += (_, _) => Close();
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        ApplyBackdrop();
    }

    private void OnThemeChanged() => Dispatcher.Invoke(ApplyBackdrop);

    private void ApplyBackdrop()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        var build = Environment.OSVersion.Version.Build;
        if (build >= 19041)
        {
            var dark = ThemeManager.IsDark ? 1 : 0;
            _ = DwmSetWindowAttribute(hwnd, DwmUseImmersiveDarkMode, ref dark, sizeof(int));
        }
        _mica = !ForceFallback && build >= 22621;
        if (_mica)
        {
            var mica = 2;
            _mica = DwmSetWindowAttribute(hwnd, DwmSystemBackdropType, ref mica, sizeof(int)) == 0;
        }
        if (_mica)
        {
            Background = Brushes.Transparent;
            if (HwndSource.FromHwnd(hwnd) is { CompositionTarget: { } target }) target.BackgroundColor = Colors.Transparent;
        }
        else SetResourceReference(BackgroundProperty, "Brush.WindowFallback");
    }

    private const int DwmUseImmersiveDarkMode = 20;
    private const int DwmSystemBackdropType = 38;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
}

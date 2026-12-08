using Android.Graphics;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Android;

/// <summary>
/// Colores del tema elegido en la app para las vistas nativas de la burbuja del pase, que no pueden usar
/// los recursos de Avalonia. Se leen al crear cada vista. «Abortar» se mantiene rojo en todos los temas.
/// </summary>
internal static class BubbleTheme
{
    public static Color Surface => Parse(ThemeService.Palette.Card);
    public static Color Edge => Parse(ThemeService.Palette.CardBorder);
    public static Color Track => Parse(ThemeService.Palette.LineStrong);
    public static Color Text => Parse(ThemeService.Palette.Text);
    public static Color Muted => Parse(ThemeService.Palette.TextTertiary);
    public static Color Terminal => Parse(ThemeService.Palette.Terminal);
    public static Color TerminalText => Parse(ThemeService.Palette.TerminalText);
    public static Color Success => Parse(ThemeService.Palette.Success);
    public static Color Warning => Parse(ThemeService.Palette.Warning);
    public static Color Danger => Parse(ThemeService.Palette.Danger);
    public static Color Accent => Parse(ThemeService.IsLight ? ThemeService.CurrentAccent.OnLight : ThemeService.CurrentAccent.OnDark);
    public static Color AccentFill => Parse(ThemeService.CurrentAccent.Fill);
    public static Color OnAccentFill => Parse(ThemeService.CurrentAccent.OnFill);
    public static int CornerDp => (int)Math.Round(ThemeService.Current.RadiusL * 1.25);

    private static Color Parse(string hex) => Color.ParseColor(hex);
}

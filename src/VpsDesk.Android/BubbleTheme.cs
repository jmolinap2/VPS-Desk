using Android.Graphics;
using Android.Graphics.Drawables;
using Avalonia.Platform;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Android;

/// <summary>
/// Colores, formas y tipografía del tema elegido en la app para las vistas nativas de la burbuja del pase, que no
/// pueden usar los recursos de Avalonia. Se leen al crear cada vista. «Abortar» se mantiene rojo en todos los temas.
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

    private static string Id => ThemeService.Current.Id;

    /// <summary>Linux: la burbuja es un cuadrado de terminal en vez de un círculo.</summary>
    public static bool SquareBubble => Id == "linux";

    /// <summary>Cyberpunk: anillo y borde en degradado cian, violeta y rosa; panel con dos esquinas recortadas.</summary>
    public static bool Neon => Id == "cyber";

    public static int[] NeonColors =>
    [
        Color.ParseColor("#00F0FF").ToArgb(),
        Color.ParseColor("#7C3AED").ToArgb(),
        Color.ParseColor("#FF2E97").ToArgb()
    ];

    /// <summary>Segmentos de la barra de avance (los mismos que los medidores de la app); 0 = barra continua.</summary>
    public static int Segments => Id switch { "cyber" => 14, "linux" => 20, _ => 0 };

    public static Typeface Regular => Font(bold: false);

    public static Typeface Bold => Font(bold: true);

    /// <summary>Fondo de un botón con la forma elegida en Apariencia.</summary>
    public static Drawable ButtonBackground(Color color, float density)
    {
        if (ThemeService.ButtonShape == "cut") return new CutDrawable(color, 11 * density);

        var background = new GradientDrawable();
        background.SetColor(color);
        var radius = ThemeService.ButtonShape switch
        {
            "sharp" => 0,
            "pill" => 999,
            _ => ThemeService.Current.RadiusM > 2 ? ThemeService.Current.RadiusM : 9
        };
        background.SetCornerRadius((float)radius * density);
        return background;
    }

    private static readonly Dictionary<string, Typeface> Fonts = new(StringComparer.Ordinal);

    private static Typeface Font(bool bold)
    {
        var fallback = bold ? Typeface.DefaultBold! : Typeface.Default!;
        if (Id == "linux") return Typeface.Create(Typeface.Monospace, bold ? TypefaceStyle.Bold : TypefaceStyle.Normal)!;

        var family = Id switch { "ubuntu" => "Ubuntu", "fedora" => "Cantarell", "cyber" => "Rajdhani", _ => null };
        if (family is null) return fallback;

        var file = $"{family}-{(bold ? "Bold" : "Regular")}.ttf";
        if (Fonts.TryGetValue(file, out var cached)) return cached;
        try
        {
            // Las fuentes viajan como recursos de Avalonia; Android solo las lee desde un archivo.
            var path = System.IO.Path.Combine(global::Android.App.Application.Context.CacheDir!.AbsolutePath, file);
            using (var source = AssetLoader.Open(new Uri($"avares://VpsDesk.UI/Assets/Fonts/{family}/{file}")))
            using (var target = System.IO.File.Create(path))
                source.CopyTo(target);
            return Fonts[file] = Typeface.CreateFromFile(path) ?? fallback;
        }
        catch (System.Exception)
        {
            // La burbuja nunca debe fallar por una tipografía.
            return fallback;
        }
    }

    private static Color Parse(string hex) => Color.ParseColor(hex);
}

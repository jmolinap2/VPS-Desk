using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using VpsDesk.Desktop.Services;

namespace VpsDesk.Desktop.Themes;

/// <summary>
/// Aplica la apariencia elegida sobre los tokens de <c>Themes/Tokens.axaml</c> en caliente.
/// Cada token de color es UNA instancia de pincel que solo cambia de color: así se actualizan a la
/// vez las vistas (DynamicResource) y lo que devuelven los convertidores desde código.
/// </summary>
public static class ThemeService
{
    private static readonly Dictionary<string, SolidColorBrush> Brushes = new(StringComparer.Ordinal);

    private static readonly SolidColorBrush[] AnsiColors = Enumerable.Range(0, 256)
        .Select(index => new SolidColorBrush(ExtendedAnsi(index)))
        .ToArray();

    public static bool IsLight { get; private set; }

    public static ThemeDefinition Current { get; private set; } = ThemeCatalog.Theme(null);

    public static ThemePalette Palette { get; private set; } = ThemeCatalog.Theme(null).Dark;

    public static AccentDefinition CurrentAccent { get; private set; } = ThemeCatalog.Accent(null, ThemeCatalog.Theme(null));

    /// <summary>Forma de botón en uso: la del tema o la que eligió el usuario.</summary>
    public static string ButtonShape { get; private set; } = ThemeCatalog.Theme(null).ButtonShape;

    /// <summary>Se avisa después de aplicar un tema, para lo que se dibuja desde código.</summary>
    public static event Action? Changed;

    /// <summary>Color de la tabla de 256 de la terminal; los 16 primeros siguen al tema.</summary>
    public static IBrush AnsiBrush(int index) => AnsiColors[Math.Clamp(index, 0, 255)];

    /// <summary>Pincel compartido de un token, p. ej. «Success.Subtle».</summary>
    public static IBrush Brush(string token)
    {
        if (!Brushes.TryGetValue(token, out var brush))
        {
            brush = new SolidColorBrush(Colors.Gray);
            Brushes[token] = brush;
        }

        return brush;
    }

    public static void Apply(Avalonia.Application application, VpsDeskSettings settings)
    {
        var theme = ThemeCatalog.Theme(settings.Theme);
        var accent = ThemeCatalog.Accent(settings.Accent, theme);
        var light = theme.HasLight && settings.ThemeMode == "light";
        var palette = light ? theme.Light! : theme.Dark;
        var style = settings.ButtonStyle == "auto" ? theme.ButtonStyle : settings.ButtonStyle;
        var shape = settings.ButtonShape == "auto" ? theme.ButtonShape : settings.ButtonShape;
        IsLight = light;
        Current = theme;
        Palette = palette;
        CurrentAccent = accent;
        ButtonShape = shape;
        var ansi = ThemeCatalog.Ansi(theme.Id);
        for (var i = 0; i < ansi.Count; i++) AnsiColors[i].Color = Color.Parse(ansi[i]);

        ApplyColors(application, theme, palette, accent, light);
        SetBrush(application, "Canvas", Mix(Color.Parse(palette.Canvas), Colors.Black, Math.Clamp(settings.BackgroundDarkness, 0, 100) / 100d));
        SetOpacity("Canvas", 100);
        SetOpacity("Surface.Card", settings.PanelOpacity);
        application.Resources["Window.Opacity"] = Math.Clamp(settings.WindowOpacity, 40, 100) / 100d;
        ApplyButtons(application, palette, accent, style, light);
        ApplyShapes(application, theme, shape);
        ApplyDensity(application, settings);
        ApplyDecorations(application, theme, palette);

        application.Resources["Font.Ui"] = FontFamily.Parse(theme.Font);
        application.RequestedThemeVariant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        Changed?.Invoke();
    }

    // La personalidad de un tema más allá del color: bordes en degradado, líneas de barrido,
    // títulos tipo HUD, tarjetas recortadas y medidores por segmentos.
    private static void ApplyDecorations(Avalonia.Application app, ThemeDefinition theme, ThemePalette palette)
    {
        var cyber = theme.Id == "cyber";

        app.Resources["Brush.Card.Edge"] = cyber ? Gradient(0xC8, diagonal: true) : Brush("Border.Card");
        app.Resources["Brush.Deco.Line"] = cyber ? Gradient(0xFF, diagonal: false) : Brush("Border.Subtle");
        app.Resources["Deco.LineHeight"] = cyber ? 2d : 0d;
        app.Resources["Deco.Scanlines"] = cyber;
        app.Resources["Deco.LetterSpacing"] = cyber ? 1.3d : 0d;
        app.Resources["Brush.Headline"] = cyber ? Brush("Accent.Text") : Brush("Text.Primary");
        app.Resources["Card.Cut"] = cyber ? 14d : 0d;
        app.Resources["Meter.Segments"] = theme.Id switch { "cyber" => 14, "linux" => 20, _ => 0 };

        // Listas desplegables: Mac y Linux marcan la opción con relleno sólido (menú nativo y vídeo
        // inverso de terminal); Cyberpunk la enmarca en neón.
        var solid = theme.Id is "mac" or "linux";
        app.Resources["Brush.Popup.Edge"] = cyber ? Gradient(0xFF, diagonal: true) : Brush("Border.Strong");
        app.Resources["Brush.Option.Selected"] = Brush(solid ? "Accent" : "Accent.Subtle");
        app.Resources["Brush.Option.Selected.Text"] = Brush(solid ? "Accent.OnAccent" : "Accent.Text");
    }

    private static LinearGradientBrush Gradient(byte alpha, bool diagonal) => new()
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, diagonal ? 1 : 0, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.FromArgb(alpha, 0x00, 0xF0, 0xFF), 0),
            new GradientStop(Color.FromArgb(alpha, 0x7C, 0x3A, 0xED), 0.5),
            new GradientStop(Color.FromArgb(alpha, 0xFF, 0x2E, 0x97), 1)
        }
    };

    // Colores 16-255 estándar: cubo 6×6×6 y escala de grises.
    private static Color ExtendedAnsi(int index)
    {
        if (index < 16) return Colors.Gray;
        if (index >= 232)
        {
            var gray = (byte)(8 + (index - 232) * 10);
            return Color.FromRgb(gray, gray, gray);
        }

        var value = index - 16;
        byte Level(int step) => (byte)(step == 0 ? 0 : 55 + step * 40);
        return Color.FromRgb(Level(value / 36), Level(value / 6 % 6), Level(value % 6));
    }

    private static void ApplyColors(Avalonia.Application app, ThemeDefinition theme, ThemePalette p, AccentDefinition accent, bool light)
    {
        var card = Color.Parse(p.Card);
        var fill = Color.Parse(accent.Fill);
        var onSurface = Color.Parse(light ? accent.OnLight : accent.OnDark);

        void Set(string token, Color color) => SetBrush(app, token, color);
        void Hex(string token, string hex) => Set(token, Color.Parse(hex));

        Hex("Canvas", p.Canvas);
        Hex("Surface.Bar", p.Bar);
        Hex("Surface.Card", p.Card);
        Hex("Surface.Inset", p.Inset);
        Hex("Surface.Raised", p.Raised);
        Hex("Surface.Code", p.Terminal);
        Hex("Code.Text", p.TerminalText);
        Hex("Terminal.Background", p.Terminal);
        Hex("Terminal.Bar", p.TerminalBar);
        Hex("Terminal.Border", p.TerminalBorder);
        Hex("Terminal.Accent", p.TerminalAccent);
        Hex("Terminal.Secondary", p.TerminalSecondary);
        Hex("Terminal.Text", p.TerminalText);
        Hex("Terminal.Muted", p.TerminalMuted);
        Hex("Border.Subtle", p.Line);
        Hex("Border.Strong", p.LineStrong);
        Hex("Border.Card", p.CardBorder);
        Hex("Text.Primary", p.Text);
        Hex("Text.Secondary", p.TextSecondary);
        Hex("Text.Tertiary", p.TextTertiary);
        Hex("Text.Disabled", p.TextDisabled);

        Set("Accent", fill);
        Set("Accent.Pressed", Mix(fill, Colors.Black, 0.2));
        Hex("Accent.OnAccent", accent.OnFill);
        Set("Accent.Text", onSurface);
        Set("Accent.Subtle", Mix(card, fill, light ? 0.12 : 0.2));
        Set("Nav.Active", Mix(Color.Parse(p.Bar), fill, light ? 0.14 : 0.22));

        foreach (var (name, hex) in new[] { ("Success", p.Success), ("Warning", p.Warning), ("Danger", p.Danger), ("Info", p.Info) })
        {
            var color = Color.Parse(hex);
            Set(name, color);
            Set(name + ".Subtle", Mix(card, color, light ? 0.1 : 0.13));
            Set(name + ".Border", Mix(card, color, 0.55));
        }

        Set("Scrim", light ? Color.FromArgb(0x66, 0x0F, 0x17, 0x2A) : Color.FromArgb(0x99, 0, 0, 0));

        // Los controles base de Fluent (casillas, pestañas, foco, selección) usan el mismo énfasis.
        var systemAccent = light ? Color.Parse(accent.OnLight) : fill;
        app.Resources["SystemAccentColor"] = systemAccent;
        app.Resources["SystemAccentColorDark1"] = Mix(systemAccent, Colors.Black, 0.15);
        app.Resources["SystemAccentColorDark2"] = Mix(systemAccent, Colors.Black, 0.3);
        app.Resources["SystemAccentColorDark3"] = Mix(systemAccent, Colors.Black, 0.45);
        app.Resources["SystemAccentColorLight1"] = Mix(systemAccent, Colors.White, 0.15);
        app.Resources["SystemAccentColorLight2"] = Mix(systemAccent, Colors.White, 0.3);
        app.Resources["SystemAccentColorLight3"] = Mix(systemAccent, Colors.White, 0.45);

        app.Resources["Card.BorderThickness"] = theme.Id == "cyber" ? new Thickness(1, 2, 1, 1) : new Thickness(1);
    }

    private static void ApplyButtons(Avalonia.Application app, ThemePalette p, AccentDefinition accent, string style, bool light)
    {
        var card = Color.Parse(p.Card);
        var fill = Color.Parse(accent.Fill);
        var accentText = Color.Parse(light ? accent.OnLight : accent.OnDark);
        var danger = Color.Parse(p.Danger);
        var text = Color.Parse(p.Text);
        var line = Color.Parse(p.LineStrong);

        var primary = fill;
        var primaryText = Color.Parse(accent.OnFill);
        var primaryBorder = fill;
        var primaryPressed = Mix(fill, Colors.Black, 0.2);
        var secondary = card;
        var secondaryBorder = line;
        var dangerFill = Mix(card, danger, light ? 0.1 : 0.13);
        var dangerBorder = danger;
        var thickness = new Thickness(1);
        IEffect? primaryEffect = null;
        IEffect? secondaryEffect = null;
        IEffect? dangerEffect = null;

        switch (style)
        {
            case "soft":
                primary = Mix(card, fill, light ? 0.2 : 0.38);
                primaryText = text;
                primaryBorder = Colors.Transparent;
                primaryPressed = Mix(card, fill, 0.5);
                secondary = Color.Parse(p.Inset);
                secondaryBorder = Colors.Transparent;
                dangerBorder = Colors.Transparent;
                break;
            case "outline":
                primary = Colors.Transparent;
                primaryText = accentText;
                primaryBorder = accentText;
                primaryPressed = Mix(card, fill, 0.25);
                secondary = Colors.Transparent;
                dangerFill = Colors.Transparent;
                thickness = new Thickness(1.5);
                break;
            case "raised":
                primaryEffect = Shadow(Mix(fill, Colors.Black, 0.5), 0, 4, 0);
                secondaryEffect = Shadow(line, 0, 4, 0);
                dangerEffect = Shadow(Mix(danger, Colors.Black, 0.45), 0, 4, 0);
                break;
            case "neon":
                secondary = Colors.Transparent;
                secondaryBorder = Color.Parse(p.TerminalAccent);
                primaryEffect = Shadow(fill, 0, 0, 16);
                secondaryEffect = Shadow(Color.Parse(p.TerminalAccent), 0, 0, 10);
                dangerEffect = Shadow(danger, 0, 0, 10);
                break;
        }

        SetBrush(app, "Button.Primary", primary);
        SetBrush(app, "Button.Primary.Text", primaryText);
        SetBrush(app, "Button.Primary.Border", primaryBorder);
        SetBrush(app, "Button.Primary.Pressed", primaryPressed);
        SetBrush(app, "Button.Secondary", secondary);
        SetBrush(app, "Button.Secondary.Border", secondaryBorder);
        SetBrush(app, "Button.Danger", dangerFill);
        SetBrush(app, "Button.Danger.Border", dangerBorder);
        app.Resources["Button.BorderThickness"] = thickness;
        app.Resources["Button.Primary.Effect"] = primaryEffect;
        app.Resources["Button.Secondary.Effect"] = secondaryEffect;
        app.Resources["Button.Danger.Effect"] = dangerEffect;
    }

    private static void ApplyShapes(Avalonia.Application app, ThemeDefinition theme, string shape)
    {
        var button = shape switch
        {
            "sharp" or "cut" => 0d,
            "pill" => 999d,
            _ => theme.RadiusM > 2 ? theme.RadiusM : 9d
        };

        app.Resources["Radius.S"] = new CornerRadius(theme.RadiusS);
        app.Resources["Radius.M"] = new CornerRadius(theme.RadiusM);
        app.Resources["Radius.L"] = new CornerRadius(theme.RadiusL);
        var top = Math.Min(24, theme.RadiusL * 1.5);
        app.Resources["Radius.XL.Top"] = new CornerRadius(top, top, 0, 0);
        app.Resources["Radius.Button"] = new CornerRadius(button);
        app.Resources["Button.Cut"] = shape == "cut" ? 11d : 0d;
        app.Resources["ControlCornerRadius"] = new CornerRadius(Math.Min(8, theme.RadiusS));
        app.Resources["OverlayCornerRadius"] = new CornerRadius(Math.Min(12, theme.RadiusM));
    }

    private static void ApplyDensity(Avalonia.Application app, VpsDeskSettings settings)
    {
        var (buttonHeight, cardPadding) = settings.Density switch
        {
            "compact" => (44d, 11d),
            "wide" => (54d, 22d),
            _ => (48d, 16d)
        };
        app.Resources["Size.Button"] = buttonHeight;
        app.Resources["Space.Card"] = new Thickness(cardPadding);

        var scale = settings.UiSize switch { "small" => 0.9, "large" => 1.12, _ => 1.0 };
        app.Resources["Ui.Scale"] = new ScaleTransform(scale, scale);
    }

    private static void SetOpacity(string token, int percent)
        => ((SolidColorBrush)Brush(token)).Opacity = Math.Clamp(percent, 40, 100) / 100d;

    private static void SetBrush(Avalonia.Application app, string token, Color color)
    {
        var brush = (SolidColorBrush)Brush(token);
        brush.Color = color;
        app.Resources["Brush." + token] = brush;
    }

    private static DropShadowEffect Shadow(Color color, double x, double y, double blur)
        => new() { Color = color, OffsetX = x, OffsetY = y, BlurRadius = blur, Opacity = 1 };

    private static Color Mix(Color from, Color to, double amount)
        => Color.FromRgb(
            (byte)Math.Round(from.R + (to.R - from.R) * amount),
            (byte)Math.Round(from.G + (to.G - from.G) * amount),
            (byte)Math.Round(from.B + (to.B - from.B) * amount));
}

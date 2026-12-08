using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Desktop.Views;

/// <summary>Datos reales que acompañan a la escena de arranque (nada de pasos simulados).</summary>
public sealed record BootInfo(string Title, string Version, IReadOnlyList<(string Label, string Value)> Lines);

/// <summary>
/// Escena de arranque de cada tema, inspirada en las animaciones de consola de HolosCoreOps: glitch con
/// panel de neón (Cyberpunk), lluvia que condensa el logo (Linux), ficha tipo neofetch (Ubuntu y Fedora),
/// descifrado (Dark) y un fundido sobrio (Mac). El logo se dibuja con cuadros, sin depender de la fuente.
/// </summary>
public sealed class BootScene : Control
{
    public const int Fps = 30;
    private const int LogoColumns = 23;
    private const int LogoRows = 16;
    private const string Noise = "01<>/\\|{}$#%&=+*";

    private static readonly Dictionary<char, string[]> Font = new()
    {
        ['V'] = ["10001", "10001", "10001", "10001", "10001", "01010", "00100"],
        ['P'] = ["11110", "10001", "10001", "11110", "10000", "10000", "10000"],
        ['S'] = ["01111", "10000", "10000", "01110", "00001", "00001", "11110"],
        ['D'] = ["11110", "10001", "10001", "10001", "10001", "10001", "11110"],
        ['E'] = ["11111", "10000", "10000", "11110", "10000", "10000", "11111"],
        ['K'] = ["10001", "10010", "10100", "11000", "10100", "10010", "10001"]
    };

    private static readonly bool[,] Logo = BuildLogo();

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1d / Fps) };
    private readonly Random _random = new(7);
    private readonly double[] _rainSpeed = new double[LogoColumns];
    private readonly int[] _rainOffset = new int[LogoColumns];
    private readonly double[,] _settle = new double[LogoRows, LogoColumns];
    private BootInfo _info = new("VPS Desk", string.Empty, []);
    private Typeface _mono = new(FontFamily.Default);
    private readonly System.Diagnostics.Stopwatch _clock = new();
    private int _frame;

    public event EventHandler? Finished;

    public BootScene()
    {
        for (var column = 0; column < LogoColumns; column++)
        {
            _rainSpeed[column] = 0.5 + _random.NextDouble() * 0.9;
            _rainOffset[column] = _random.Next(LogoRows + 8);
            for (var row = 0; row < LogoRows; row++)
                _settle[row, column] = 12 + _random.NextDouble() * 22 + column * 0.3;
        }

        _timer.Tick += (_, _) =>
        {
            // Por reloj y no por ticks: en un teléfono lento se saltan fotogramas en vez de alargar la espera.
            _frame = Math.Min(TotalFrames, (int)(_clock.Elapsed.TotalSeconds * Fps));
            InvalidateVisual();
            if (_frame < TotalFrames) return;
            _timer.Stop();
            Finished?.Invoke(this, EventArgs.Empty);
        };
    }

    /// <summary>Mac es más corta: su escena es solo un fundido.</summary>
    public static int TotalFrames => ThemeService.Current.Id == "mac" ? 42 : 84;

    public void Play(BootInfo info)
    {
        _info = info;
        _frame = 0;
        _clock.Restart();
        if (this.TryFindResource("Font.Mono", out var value) && value is FontFamily mono) _mono = new Typeface(mono);
        _timer.Start();
        InvalidateVisual();
    }

    public void Stop() => _timer.Stop();

    /// <summary>Fija un fotograma concreto (para capturas de comprobación).</summary>
    public void ShowFrame(int frame)
    {
        _timer.Stop();
        _frame = frame;
        InvalidateVisual();
    }

    private double Progress => Math.Clamp(_frame / (double)TotalFrames, 0, 1);

    public override void Render(DrawingContext context)
    {
        var palette = ThemeService.Palette;
        context.FillRectangle(new SolidColorBrush(Color.Parse(palette.Canvas)), new Rect(Bounds.Size));

        var cell = Math.Min(14, Math.Min(Bounds.Width * 0.74 / LogoColumns, Bounds.Height * 0.4 / LogoRows));
        if (cell < 2) return;
        var origin = new Point((Bounds.Width - cell * LogoColumns) / 2, Math.Max(24, Bounds.Height * 0.18));
        var below = origin.Y + cell * LogoRows + 28;

        switch (ThemeService.Current.Id)
        {
            case "cyber":
                DrawGlitch(context, origin, cell);
                DrawHud(context, below);
                break;
            case "linux":
                DrawRain(context, origin, cell);
                DrawBootLog(context, below);
                break;
            case "ubuntu":
            case "fedora":
                DrawReveal(context, origin, cell);
                DrawFetch(context, below);
                break;
            case "mac":
                DrawFade(context, origin, cell, below);
                break;
            default:
                DrawDecrypt(context, origin, cell);
                DrawFetch(context, below);
                break;
        }
    }

    // ───────────────────────── logo ─────────────────────────

    private static bool[,] BuildLogo()
    {
        var logo = new bool[LogoRows, LogoColumns];
        Stamp("VPS", 3, 0);
        Stamp("DESK", 0, 9);
        return logo;

        void Stamp(string word, int left, int top)
        {
            for (var i = 0; i < word.Length; i++)
            {
                var glyph = Font[word[i]];
                for (var row = 0; row < 7; row++)
                    for (var column = 0; column < 5; column++)
                        if (glyph[row][column] == '1') logo[top + row, left + i * 6 + column] = true;
            }
        }
    }

    private static void Pixel(DrawingContext context, Point origin, double cell, int row, int column, Color color, double shiftX = 0, bool shadow = true)
    {
        var rect = new Rect(origin.X + column * cell + shiftX, origin.Y + row * cell, cell - 1.4, cell - 1.4);
        // Sombra extruida: da volumen sin depender de caracteres de caja.
        if (shadow) context.FillRectangle(new SolidColorBrush(color, 0.28), rect.Translate(new Vector(cell * 0.3, cell * 0.3)));
        context.FillRectangle(new SolidColorBrush(color), rect);
    }

    private static Color Ramp(double t, params Color[] stops)
    {
        t = Math.Clamp(t, 0, 1);
        var segment = t * (stops.Length - 1);
        var index = Math.Min((int)segment, stops.Length - 2);
        var fraction = segment - index;
        var (from, to) = (stops[index], stops[index + 1]);
        return Color.FromRgb(
            (byte)(from.R + (to.R - from.R) * fraction),
            (byte)(from.G + (to.G - from.G) * fraction),
            (byte)(from.B + (to.B - from.B) * fraction));
    }

    private Color LogoColor(int column)
    {
        var t = column / (double)(LogoColumns - 1);
        var light = ThemeService.IsLight;
        return ThemeService.Current.Id switch
        {
            "cyber" => Ramp(t, Color.Parse("#00F0FF"), Color.Parse("#7C3AED"), Color.Parse("#FF2E97")),
            "ubuntu" => Ramp(t, Color.Parse("#E95420"), Color.Parse(light ? "#77216F" : "#AD7FA8")),
            "fedora" => Ramp(t, Color.Parse("#3C6EB4"), Color.Parse(light ? "#5B30B8" : "#C0A4FF")),
            "linux" => Color.Parse("#4AF626"),
            "mac" => Color.Parse(ThemeService.Palette.Text),
            _ => Ramp(t, Color.Parse("#2DD4BF"), Color.Parse("#7C3AED"))
        };
    }

    private void DrawGlitch(DrawingContext context, Point origin, double cell)
    {
        // Dos ráfagas, como en la consola de Holos: al entrar y poco antes de terminar.
        static double Burst(int frame, int start, int length)
            => frame >= start && frame < start + length ? 1 - (frame - start) / (double)length : 0;
        var chaos = Math.Max(Burst(_frame, 0, 36), Burst(_frame, 54, 14));

        for (var row = 0; row < LogoRows; row++)
        {
            var shift = _random.NextDouble() < chaos * 0.7 ? (_random.NextDouble() - 0.5) * cell * 7 * chaos : 0;
            for (var column = 0; column < LogoColumns; column++)
            {
                if (!Logo[row, column]) continue;
                if (shift != 0)
                {
                    Pixel(context, origin, cell, row, column, Color.Parse("#00F0FF"), shift - cell * 0.4, shadow: false);
                    Pixel(context, origin, cell, row, column, Color.Parse("#FF2E97"), shift + cell * 0.4, shadow: false);
                }
                else if (_random.NextDouble() < chaos * 0.12)
                {
                    DrawText(context, Noise[_random.Next(Noise.Length)].ToString(), new Point(origin.X + column * cell, origin.Y + row * cell), cell, Color.Parse("#FF3B7B"));
                }
                else
                {
                    Pixel(context, origin, cell, row, column, LogoColor(column));
                }
            }
        }
    }

    private void DrawRain(DrawingContext context, Point origin, double cell)
    {
        for (var column = 0; column < LogoColumns; column++)
        {
            for (var row = 0; row < LogoRows; row++)
            {
                if (_frame >= _settle[row, column])
                {
                    if (Logo[row, column]) Pixel(context, origin, cell, row, column, LogoColor(column));
                    continue;
                }

                var distance = (_frame * _rainSpeed[column] + _rainOffset[column]) % (LogoRows + 8) - row;
                if (distance < 0 || distance >= 6) continue;
                var color = distance < 1 ? Color.Parse("#DCFFDC") : Color.FromRgb(0, (byte)(220 - distance * 32), 70);
                DrawText(context, Noise[_random.Next(Noise.Length)].ToString(), new Point(origin.X + column * cell, origin.Y + row * cell), cell, color);
            }
        }
    }

    private void DrawReveal(DrawingContext context, Point origin, double cell)
    {
        var rows = (int)(Progress / 0.4 * LogoRows);
        for (var row = 0; row < Math.Min(rows, LogoRows); row++)
            for (var column = 0; column < LogoColumns; column++)
                if (Logo[row, column]) Pixel(context, origin, cell, row, column, LogoColor(column));
    }

    private void DrawDecrypt(DrawingContext context, Point origin, double cell)
    {
        var resolve = Progress / 0.5;
        for (var row = 0; row < LogoRows; row++)
        {
            for (var column = 0; column < LogoColumns; column++)
            {
                if (!Logo[row, column]) continue;
                if (column / (double)LogoColumns > resolve)
                    DrawText(context, Noise[_random.Next(Noise.Length)].ToString(), new Point(origin.X + column * cell, origin.Y + row * cell), cell, Color.Parse(ThemeService.Palette.TextTertiary));
                else
                    Pixel(context, origin, cell, row, column, LogoColor(column));
            }
        }
    }

    private void DrawFade(DrawingContext context, Point origin, double cell, double below)
    {
        var alpha = Math.Clamp(Progress / 0.55, 0, 1);
        using (context.PushOpacity(alpha))
        {
            for (var row = 0; row < LogoRows; row++)
                for (var column = 0; column < LogoColumns; column++)
                    if (Logo[row, column]) Pixel(context, origin, cell, row, column, LogoColor(column), shadow: false);
        }

        var width = Math.Min(220, Bounds.Width * 0.55);
        var track = new Rect((Bounds.Width - width) / 2, below, width, 5);
        context.DrawRectangle(new SolidColorBrush(Color.Parse(ThemeService.Palette.Line)), null, track, 2.5, 2.5);
        context.DrawRectangle(new SolidColorBrush(Color.Parse(ThemeService.CurrentAccent.Fill)), null,
            track.WithWidth(width * Progress), 2.5, 2.5);
        Centered(context, _info.Version, below + 20, 12, Color.Parse(ThemeService.Palette.TextTertiary));
    }

    // ───────────────────────── textos ─────────────────────────

    private FormattedText Format(string text, double size, Color color, FontWeight weight = FontWeight.Normal)
        => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            new Typeface(_mono.FontFamily, FontStyle.Normal, weight), size, new SolidColorBrush(color));

    private void DrawText(DrawingContext context, string text, Point point, double size, Color color, FontWeight weight = FontWeight.Normal)
        => context.DrawText(Format(text, size, color, weight), point);

    private void Centered(DrawingContext context, string text, double y, double size, Color color)
    {
        var formatted = Format(text, size, color);
        context.DrawText(formatted, new Point((Bounds.Width - formatted.Width) / 2, y));
    }

    private static string Fit(string text, int width) => text.Length <= width ? text : text[..(width - 1)] + "…";

    private (double Left, double Width) Block()
    {
        var width = Math.Min(360, Bounds.Width - 32);
        return ((Bounds.Width - width) / 2, width);
    }

    /// <summary>Líneas de sistema al estilo de un arranque de Linux.</summary>
    private void DrawBootLog(DrawingContext context, double top)
    {
        var (left, _) = Block();
        var visible = (int)((Progress - 0.25) / 0.6 * _info.Lines.Count + 1);
        for (var i = 0; i < Math.Min(visible, _info.Lines.Count); i++)
        {
            var y = top + i * 21;
            DrawText(context, "[  OK  ]", new Point(left, y), 12.5, Color.Parse("#6DFF4D"), FontWeight.Bold);
            DrawText(context, Fit($"{_info.Lines[i].Label}: {_info.Lines[i].Value}", 34), new Point(left + 70, y), 12.5, Color.Parse(ThemeService.Palette.TextSecondary));
        }

        if (Progress > 0.9) DrawText(context, "login: _", new Point(left, top + _info.Lines.Count * 21 + 8), 12.5, Color.Parse("#6DFF4D"));
    }

    /// <summary>Ficha tipo neofetch, con la tira de colores de la terminal del tema.</summary>
    private void DrawFetch(DrawingContext context, double top)
    {
        var (left, width) = Block();
        var accent = Color.Parse(ThemeService.IsLight ? ThemeService.CurrentAccent.OnLight : ThemeService.CurrentAccent.OnDark);
        var text = Color.Parse(ThemeService.Palette.Text);
        var muted = Color.Parse(ThemeService.Palette.TextTertiary);

        DrawText(context, _info.Title, new Point(left, top), 14, accent, FontWeight.Bold);
        context.FillRectangle(new SolidColorBrush(Color.Parse(ThemeService.Palette.LineStrong)), new Rect(left, top + 22, width, 1));

        var visible = (int)((Progress - 0.2) / 0.6 * _info.Lines.Count + 1);
        for (var i = 0; i < Math.Min(visible, _info.Lines.Count); i++)
        {
            var y = top + 32 + i * 21;
            DrawText(context, _info.Lines[i].Label, new Point(left, y), 12.5, accent);
            DrawText(context, Fit(_info.Lines[i].Value, 30), new Point(left + 108, y), 12.5, text);
        }

        var strip = top + 40 + _info.Lines.Count * 21;
        if (Progress > 0.7)
            for (var i = 0; i < 8; i++)
                context.FillRectangle(ThemeService.AnsiBrush(i + 8), new Rect(left + i * 26, strip, 24, 12));
        DrawText(context, _info.Version, new Point(left, strip + 24), 11.5, muted);
    }

    /// <summary>Panel de neón: marco violeta, título amarillo, etiqueta rosa y medidores que se llenan.</summary>
    private void DrawHud(DrawingContext context, double top)
    {
        var (left, width) = Block();
        var height = 30 + _info.Lines.Count * 23 + 8;
        var frame = new Rect(left, top, width, height);
        context.FillRectangle(new SolidColorBrush(Color.Parse("#0E1120")), frame);
        context.DrawRectangle(null, new Pen(new SolidColorBrush(Color.Parse("#7C3AED")), 2), frame);

        Chip(context, "VPS DESK", new Point(left + 10, top - 9), Color.Parse("#FCEE0A"), Color.Parse("#141000"));
        var version = Format(_info.Version, 11, Color.Parse("#1C0411"), FontWeight.Bold);
        Chip(context, _info.Version, new Point(left + width - version.Width - 22, top - 9), Color.Parse("#FF2E97"), Color.Parse("#1C0411"));

        for (var i = 0; i < _info.Lines.Count; i++)
        {
            var y = top + 22 + i * 23;
            var filled = (int)Math.Clamp((_frame - 18 - i * 7) / 3.0, 0, 5);
            DrawText(context, "►", new Point(left + 10, y), 11, Color.Parse("#00F0FF"));
            DrawText(context, Fit(_info.Lines[i].Label, 11), new Point(left + 26, y), 12, Color.Parse("#FCEE0A"), FontWeight.Bold);
            for (var block = 0; block < 5; block++)
                context.FillRectangle(new SolidColorBrush(Color.Parse(block < filled ? "#00F5A0" : "#2A2F4A")),
                    new Rect(left + 118 + block * 9, y + 3, 7, 10));
            if (filled == 5)
                DrawText(context, Fit(_info.Lines[i].Value, (int)((width - 180) / 7.4)), new Point(left + 170, y), 12, Color.Parse("#EEF6FF"));
        }
    }

    private void Chip(DrawingContext context, string text, Point point, Color background, Color foreground)
    {
        var formatted = Format(text, 11, foreground, FontWeight.Bold);
        context.FillRectangle(new SolidColorBrush(background), new Rect(point.X, point.Y, formatted.Width + 12, 18));
        context.DrawText(formatted, new Point(point.X + 6, point.Y + (18 - formatted.Height) / 2));
    }
}

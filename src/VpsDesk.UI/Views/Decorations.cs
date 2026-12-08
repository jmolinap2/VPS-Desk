using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace VpsDesk.Desktop.Views;

/// <summary>Líneas de barrido muy suaves sobre toda la app (tema Cyberpunk). No recibe toques.</summary>
public sealed class ScanlineOverlay : Control
{
    private static readonly IBrush Line = new SolidColorBrush(Color.FromArgb(0x12, 0x8F, 0xF8, 0xFF));

    public ScanlineOverlay()
    {
        IsHitTestVisible = false;
        Bind(IsVisibleProperty, this.GetResourceObservable("Deco.Scanlines", value => value is true));
    }

    public override void Render(DrawingContext context)
    {
        for (var y = 0d; y < Bounds.Height; y += 4)
            context.FillRectangle(Line, new Rect(0, y, Bounds.Width, 1));
    }
}

/// <summary>
/// Medidor de uso (0-100). Los temas de consola lo dibujan por segmentos; los demás, como una barra continua.
/// </summary>
public sealed class UsageMeter : Control
{
    public static readonly StyledProperty<double> ValueProperty = AvaloniaProperty.Register<UsageMeter, double>(nameof(Value));
    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<UsageMeter, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> TrackProperty = AvaloniaProperty.Register<UsageMeter, IBrush?>(nameof(Track));
    public static readonly StyledProperty<int> SegmentsProperty = AvaloniaProperty.Register<UsageMeter, int>(nameof(Segments));

    static UsageMeter() => AffectsRender<UsageMeter>(ValueProperty, FillProperty, TrackProperty, SegmentsProperty);

    public UsageMeter()
    {
        Height = 8;
        Bind(SegmentsProperty, this.GetResourceObservable("Meter.Segments", value => value is int count ? count : 0));
        Bind(TrackProperty, this.GetResourceObservable("Brush.Surface.Inset"));
    }

    public double Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? Track { get => GetValue(TrackProperty); set => SetValue(TrackProperty, value); }
    public int Segments { get => GetValue(SegmentsProperty); set => SetValue(SegmentsProperty, value); }

    public override void Render(DrawingContext context)
    {
        var ratio = Math.Clamp(double.IsNaN(Value) ? 0 : Value / 100, 0, 1);
        var (width, height) = (Bounds.Width, Bounds.Height);

        if (Segments <= 0)
        {
            context.DrawRectangle(Track, null, new Rect(0, 0, width, height), height / 2, height / 2);
            if (ratio > 0) context.DrawRectangle(Fill, null, new Rect(0, 0, Math.Max(height, width * ratio), height), height / 2, height / 2);
            return;
        }

        const double gap = 2;
        var segment = (width - gap * (Segments - 1)) / Segments;
        // Un uso mayor que cero siempre enciende al menos un segmento.
        var lit = ratio <= 0 ? 0 : Math.Max(1, (int)Math.Round(ratio * Segments));
        for (var i = 0; i < Segments; i++)
            context.FillRectangle((i < lit ? Fill : Track) ?? Brushes.Gray, new Rect(i * (segment + gap), 0, segment, height));
    }
}

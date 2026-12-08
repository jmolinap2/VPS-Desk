using Android.Content;
using Android.Graphics;
using Android.OS;
using Android.Views;
using Path = Android.Graphics.Path;

namespace VpsDesk.Android;

internal enum BubbleState { Running, Success, Warning, Failure }

/// <summary>
/// Burbuja flotante del pase: un anillo que gira mientras el pase corre y que queda fijo en verde, ámbar o rojo
/// cuando termina. Es un círculo, salvo en Linux (cuadrado); en Cyberpunk el avance va en degradado. Se dibuja a mano para no depender de recursos ni de la interfaz de Avalonia.
/// </summary>
internal sealed class OverlayBubbleView : View
{
    private readonly Paint _fill = new(PaintFlags.AntiAlias);
    private readonly Paint _ring = new(PaintFlags.AntiAlias);
    private readonly Paint _glyph = new(PaintFlags.AntiAlias);
    private readonly Paint _track = new(PaintFlags.AntiAlias);
    private float _percent;
    private readonly RectF _arc = new();
    private readonly Path _outline = new();
    private readonly Path _segment = new();
    private readonly bool _square = BubbleTheme.SquareBubble;
    private readonly bool _neon = BubbleTheme.Neon;
    private SweepGradient? _sweep;
    private int _sweepSize;
    private readonly Handler _handler = new(Looper.MainLooper!);
    private readonly Action _tick;
    private BubbleState _state = BubbleState.Running;
    private float _angle;
    private bool _spinning;

    public OverlayBubbleView(Context context) : base(context)
    {
        _fill.Color = BubbleTheme.Surface;
        _ring.SetStyle(Paint.Style.Stroke);
        _ring.StrokeCap = _square ? Paint.Cap.Butt : Paint.Cap.Round;
        _track.SetStyle(Paint.Style.Stroke);
        _track.Color = BubbleTheme.Track;
        _glyph.Color = BubbleTheme.Text;
        _glyph.TextAlign = Paint.Align.Center;
        _glyph.SetTypeface(BubbleTheme.Bold);
        _tick = Tick;
        ContentDescription = "Pase en curso de VPS Desk";
    }

    public void SetState(BubbleState state)
    {
        _state = state;
        UpdateSpinning();
        Invalidate();
    }

    /// <summary>Avance real del pase (0-100). Con 0 el anillo gira; con avance se llena como un arco.</summary>
    public void SetProgress(double percent)
    {
        _percent = (float)System.Math.Clamp(percent, 0, 100);
        UpdateSpinning();
        Invalidate();
    }

    private void UpdateSpinning()
    {
        if (_state == BubbleState.Running && _percent <= 0f) StartSpinning();
        else _spinning = false;
    }

    protected override void OnAttachedToWindow()
    {
        base.OnAttachedToWindow();
        UpdateSpinning();
    }

    protected override void OnDetachedFromWindow()
    {
        _spinning = false;
        base.OnDetachedFromWindow();
    }

    private void StartSpinning()
    {
        if (_spinning) return;
        _spinning = true;
        _handler.PostDelayed(_tick, 30);
    }

    private void Tick()
    {
        if (!_spinning) return;
        _angle = (_angle + 9f) % 360f;
        Invalidate();
        _handler.PostDelayed(_tick, 30);
    }

    protected override void OnDraw(Canvas? canvas)
    {
        base.OnDraw(canvas);
        if (canvas is null) return;

        var size = Math.Min(Width, Height);
        var stroke = size * 0.09f;
        var cx = Width / 2f;
        var cy = Height / 2f;
        if (_square) canvas.DrawRect(cx - size / 2f + 1f, cy - size / 2f + 1f, cx + size / 2f - 1f, cy + size / 2f - 1f, _fill);
        else canvas.DrawCircle(cx, cy, size / 2f - 1f, _fill);

        var inset = stroke / 2f + size * 0.05f;
        _arc.Set(cx - size / 2f + inset, cy - size / 2f + inset, cx + size / 2f - inset, cy + size / 2f - inset);
        _ring.StrokeWidth = stroke;
        _ring.Color = _state switch
        {
            BubbleState.Success => BubbleTheme.Success,
            BubbleState.Warning => BubbleTheme.Warning,
            BubbleState.Failure => BubbleTheme.Danger,
            _ => BubbleTheme.Accent
        };
        var spinning = _state == BubbleState.Running && _percent <= 0f;
        // El degradado es solo para el pase en marcha: el resultado se sigue leyendo por su color.
        ApplyNeon(cx, cy, size, spinning ? _angle : -90f);
        _track.StrokeWidth = stroke;
        if (_square) DrawSquare(canvas, spinning);
        else if (spinning) canvas.DrawArc(_arc, _angle, 110f, false, _ring);
        else if (_state == BubbleState.Running)
        {
            canvas.DrawOval(_arc, _track);
            canvas.DrawArc(_arc, -90f, _percent * 3.6f, false, _ring);
        }
        else canvas.DrawOval(_arc, _ring);

        var showPercent = _state == BubbleState.Running && _percent > 0f;
        _glyph.TextSize = size * (showPercent ? 0.27f : 0.34f);
        var text = _state switch
        {
            BubbleState.Success => "✓",
            BubbleState.Running => showPercent ? $"{(int)_percent}%" : "VD",
            _ => "!"
        };
        canvas.DrawText(text, cx, cy - (_glyph.Descent() + _glyph.Ascent()) / 2f, _glyph);
    }

    private void ApplyNeon(float cx, float cy, int size, float startAngle)
    {
        if (!_neon || _state != BubbleState.Running)
        {
            _ring.SetShader(null);
            return;
        }

        if (_sweep is null || _sweepSize != size)
        {
            var colors = BubbleTheme.NeonColors;
            // El primer color se repite al final para que no se note la costura.
            _sweep = new SweepGradient(cx, cy, [colors[0], colors[1], colors[2], colors[0]], null);
            _sweepSize = size;
        }

        using var rotation = new Matrix();
        rotation.SetRotate(startAngle, cx, cy);
        _sweep.SetLocalMatrix(rotation);
        _ring.SetShader(_sweep);
    }

    // El mismo anillo recorriendo el borde de un cuadrado, desde el centro del lado superior.
    private void DrawSquare(Canvas canvas, bool spinning)
    {
        _outline.Reset();
        _outline.MoveTo(_arc.CenterX(), _arc.Top);
        _outline.LineTo(_arc.Right, _arc.Top);
        _outline.LineTo(_arc.Right, _arc.Bottom);
        _outline.LineTo(_arc.Left, _arc.Bottom);
        _outline.LineTo(_arc.Left, _arc.Top);
        _outline.Close();

        if (_state != BubbleState.Running)
        {
            canvas.DrawPath(_outline, _ring);
            return;
        }

        if (!spinning) canvas.DrawPath(_outline, _track);
        using var measure = new PathMeasure(_outline, false);
        var length = measure.Length;
        var start = spinning ? _angle / 360f * length : 0f;
        var end = start + (spinning ? 110f / 360f : _percent / 100f) * length;
        _segment.Reset();
        measure.GetSegment(start, System.Math.Min(end, length), _segment, true);
        if (end > length) measure.GetSegment(0f, end - length, _segment, true);
        canvas.DrawPath(_segment, _ring);
    }
}

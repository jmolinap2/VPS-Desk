using Android.Content;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Path = Android.Graphics.Path;

namespace VpsDesk.Android;

/// <summary>Fondo con dos esquinas opuestas recortadas (como las tarjetas de Cyberpunk) y borde opcional.</summary>
internal sealed class CutDrawable : Drawable
{
    private readonly Paint _fill = new(PaintFlags.AntiAlias);
    private readonly Paint _stroke = new(PaintFlags.AntiAlias);
    private readonly Path _path = new();
    private readonly float _cut;
    private readonly float _strokeWidth;
    private readonly int[]? _strokeColors;

    public CutDrawable(Color fill, float cut, float strokeWidth = 0, int[]? strokeColors = null)
    {
        _fill.Color = fill;
        _cut = cut;
        _strokeWidth = strokeWidth;
        _strokeColors = strokeColors;
        _stroke.SetStyle(Paint.Style.Stroke);
        _stroke.StrokeWidth = strokeWidth;
    }

    protected override void OnBoundsChange(Rect bounds)
    {
        base.OnBoundsChange(bounds);
        var half = _strokeWidth / 2f;
        float left = bounds.Left + half, top = bounds.Top + half, right = bounds.Right - half, bottom = bounds.Bottom - half;
        _path.Reset();
        _path.MoveTo(left + _cut, top);
        _path.LineTo(right, top);
        _path.LineTo(right, bottom - _cut);
        _path.LineTo(right - _cut, bottom);
        _path.LineTo(left, bottom);
        _path.LineTo(left, top + _cut);
        _path.Close();
        if (_strokeColors is not null)
            _stroke.SetShader(new LinearGradient(left, top, right, bottom, _strokeColors, null, Shader.TileMode.Clamp!));
    }

    public override void Draw(Canvas canvas)
    {
        canvas.DrawPath(_path, _fill);
        if (_strokeWidth > 0) canvas.DrawPath(_path, _stroke);
    }

    public override void SetAlpha(int alpha) => _fill.Alpha = alpha;

    public override void SetColorFilter(ColorFilter? colorFilter) => _fill.SetColorFilter(colorFilter);

    public override int Opacity => (int)Format.Translucent;
}

/// <summary>Barra de avance por segmentos; sin porcentaje todavía, un bloque corto la recorre.</summary>
internal sealed class SegmentBar : View
{
    private readonly Paint _lit = new();
    private readonly Paint _off = new();
    private readonly Handler _handler = new(Looper.MainLooper!);
    private readonly Action _tick;
    private readonly int _segments;
    private int _percent;
    private int _offset;
    private bool _indeterminate;
    private bool _running;

    public SegmentBar(Context context, int segments, Color lit, Color off) : base(context)
    {
        _segments = segments;
        _lit.Color = lit;
        _off.Color = off;
        _tick = Tick;
    }

    public void Set(int percent, bool indeterminate)
    {
        _percent = System.Math.Clamp(percent, 0, 100);
        _indeterminate = indeterminate;
        if (!indeterminate) _running = false;
        else if (!_running)
        {
            _running = true;
            _handler.PostDelayed(_tick, 90);
        }
        Invalidate();
    }

    private void Tick()
    {
        if (!_running) return;
        _offset = (_offset + 1) % _segments;
        Invalidate();
        _handler.PostDelayed(_tick, 90);
    }

    protected override void OnDetachedFromWindow()
    {
        _running = false;
        base.OnDetachedFromWindow();
    }

    protected override void OnDraw(Canvas canvas)
    {
        base.OnDraw(canvas);
        var gap = 2 * Resources!.DisplayMetrics!.Density;
        var width = (Width - gap * (_segments - 1)) / _segments;
        var filled = _percent <= 0 ? 0 : System.Math.Max(1, (int)System.Math.Round(_percent / 100.0 * _segments));
        for (var i = 0; i < _segments; i++)
        {
            var on = _indeterminate ? (i - _offset + _segments) % _segments < 3 : i < filled;
            var x = i * (width + gap);
            canvas.DrawRect(x, 0, x + width, Height, on ? _lit : _off);
        }
    }
}

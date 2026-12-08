using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace VpsDesk.Desktop.Themes;

/// <summary>Forma «cortada»: recorta dos esquinas opuestas. Size = 0 no recorta nada.</summary>
public static class CutCorner
{
    public static readonly AttachedProperty<double> SizeProperty =
        AvaloniaProperty.RegisterAttached<Control, double>("Size", typeof(CutCorner));

    static CutCorner()
    {
        SizeProperty.Changed.AddClassHandler<Control>((control, _) =>
        {
            control.SizeChanged -= OnSizeChanged;
            if (GetSize(control) > 0) control.SizeChanged += OnSizeChanged;
            Apply(control);
        });
    }

    public static double GetSize(Control control) => control.GetValue(SizeProperty);

    public static void SetSize(Control control, double value) => control.SetValue(SizeProperty, value);

    private static void OnSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        if (sender is Control control) Apply(control);
    }

    private static void Apply(Control control)
    {
        var cut = GetSize(control);
        var (width, height) = (control.Bounds.Width, control.Bounds.Height);
        if (cut <= 0 || width <= cut * 2 || height <= cut)
        {
            control.Clip = null;
            return;
        }

        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(new Point(cut, 0), isFilled: true);
            context.LineTo(new Point(width, 0));
            context.LineTo(new Point(width, height - cut));
            context.LineTo(new Point(width - cut, height));
            context.LineTo(new Point(0, height));
            context.LineTo(new Point(0, cut));
            context.EndFigure(isClosed: true);
        }

        control.Clip = geometry;
    }
}

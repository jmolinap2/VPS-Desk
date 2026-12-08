using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Desktop.Views;

/// <summary>
/// Al cambiar de tema en caliente cambia la tipografía, pero algunos textos conservan la medida anterior y
/// quedan recortados («Envia»). Se vuelve a medir todo lo que ya está en pantalla.
/// </summary>
internal static class ThemeRelayout
{
    public static void Attach(Control root)
    {
        void Remeasure() => Dispatcher.UIThread.Post(() =>
        {
            foreach (var child in root.GetVisualDescendants().OfType<Layoutable>()) child.InvalidateMeasure();
        }, DispatcherPriority.Background);

        root.AttachedToVisualTree += (_, _) => ThemeService.Changed += Remeasure;
        root.DetachedFromVisualTree += (_, _) => ThemeService.Changed -= Remeasure;
    }
}

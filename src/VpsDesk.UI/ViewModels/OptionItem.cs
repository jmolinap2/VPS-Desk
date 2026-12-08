using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace VpsDesk.Desktop.ViewModels;

/// <summary>Una opción de una lista de ajustes. El texto se recalcula al cambiar de idioma sin perder la selección.</summary>
public sealed class OptionItem(string id, Func<string> label, Func<string>? detail = null) : ObservableObject
{
    public string Id { get; } = id;
    public string Label => label();
    public string Detail => detail?.Invoke() ?? string.Empty;

    /// <summary>Muestras de color (solo temas y colores de énfasis).</summary>
    public IBrush? Swatch { get; set; }
    public IBrush? Background { get; init; }
    public IBrush? Surface { get; init; }

    public void Refresh()
    {
        OnPropertyChanged(nameof(Label));
        OnPropertyChanged(nameof(Detail));
        OnPropertyChanged(nameof(Swatch));
    }
}

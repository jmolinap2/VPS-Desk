using Avalonia.Controls;
using Avalonia.Interactivity;

namespace VpsDesk.Desktop.Views;

public partial class AppearanceView : UserControl
{
    public AppearanceView()
    {
        InitializeComponent();
    }

    private void OnStartupPreviewClick(object? sender, RoutedEventArgs e) => BootOverlay.Replay();
}

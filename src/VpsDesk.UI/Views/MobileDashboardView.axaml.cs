using Avalonia.Controls;
using Avalonia.Interactivity;

namespace VpsDesk.Desktop.Views;

public partial class MobileDashboardView : UserControl
{
    public MobileDashboardView()
    {
        InitializeComponent();
    }

    private void OnChangeResourcesClick(object? sender, RoutedEventArgs e)
    {
        ResourceBars.IsVisible = !ResourceBars.IsVisible;
        ResourceCards.IsVisible = !ResourceBars.IsVisible;
    }
}

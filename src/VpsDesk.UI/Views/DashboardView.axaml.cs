using Avalonia.Controls;
using Avalonia.Interactivity;

namespace VpsDesk.Desktop.Views;

public partial class DashboardView : UserControl
{
    public DashboardView()
    {
        InitializeComponent();
    }

    private void OnChangeResourcesClick(object? sender, RoutedEventArgs e)
    {
        ResourceBars.IsVisible = !ResourceBars.IsVisible;
        ResourceCards.IsVisible = !ResourceBars.IsVisible;
    }
}

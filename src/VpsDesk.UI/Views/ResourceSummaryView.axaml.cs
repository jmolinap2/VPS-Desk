using Avalonia.Controls;
using Avalonia.Interactivity;
using VpsDesk.Desktop.Localization;
using VpsDesk.Desktop.Services;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

public partial class ResourceSummaryView : UserControl
{
    public ResourceSummaryView() => InitializeComponent();

    private async void OnCopyClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainWindowViewModel model) return;
        var report = model.BuildResourceReport();
        if (report is null)
        {
            Toast.Warning(LocalizationService.T("Dashboard_NoResourceSample"));
            return;
        }
        await DeploymentReportActions.CopyTextAsync(this, report);
    }
}

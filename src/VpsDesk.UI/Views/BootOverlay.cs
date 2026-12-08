using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using VpsDesk.Application.Updates;
using VpsDesk.Desktop.Localization;
using VpsDesk.Desktop.Services;
using VpsDesk.Desktop.Themes;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

/// <summary>
/// Capa que muestra la escena de arranque por encima de la app. Se salta con un toque o una tecla, se
/// apaga en Ajustes y desde allí se puede volver a ver. Solo se reproduce sola una vez por ejecución.
/// </summary>
public sealed class BootOverlay : UserControl
{
    private static bool _playedThisRun;

    private readonly BootScene _scene = new();

    /// <summary>Ajustes pide ver la escena del tema actual.</summary>
    public static event Action? ReplayRequested;

    public static void Replay() => ReplayRequested?.Invoke();

    public BootOverlay()
    {
        Content = _scene;
        IsVisible = false;
        Focusable = true;
        Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(220) }];
        _scene.Finished += (_, _) => DispatcherTimer.RunOnce(Close, TimeSpan.FromMilliseconds(350));
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        ReplayRequested += Open;
        if (_playedThisRun || DataContext is not MainWindowViewModel vm) return;
        _playedThisRun = true;
        if (vm.SettingsModule.StartupAnimation) Open();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        ReplayRequested -= Open;
        _scene.Stop();
    }

    private void Open()
    {
        if (DataContext is not MainWindowViewModel vm) return;
        IsVisible = true;
        IsHitTestVisible = true;
        Opacity = 1;
        _scene.Play(Describe(vm));
        Focus();
    }

    private void Close()
    {
        if (!IsVisible || !IsHitTestVisible) return;
        _scene.Stop();
        IsHitTestVisible = false;
        Opacity = 0;
        DispatcherTimer.RunOnce(() =>
        {
            // Si se volvió a abrir mientras se desvanecía, se queda.
            if (!IsHitTestVisible) IsVisible = false;
        }, TimeSpan.FromMilliseconds(260));
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Handled = true;
        Close();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        e.Handled = true;
        Close();
    }

    internal static BootInfo Describe(MainWindowViewModel vm)
    {
        var platform = AppUpdatePlatform.Current;
        var version = platform.IsSupported
            ? platform.CurrentVersionName
            : typeof(BootOverlay).Assembly.GetName().Version?.ToString(3) ?? string.Empty;
        var server = vm.ActiveServerId is null ? LocalizationService.T("Boot_NoServer") : vm.SelectedServerName;

        return new BootInfo(
            "vps-desk@" + ThemeService.Current.Id,
            "v" + version,
            [
                (LocalizationService.T("Boot_Theme"), ThemeService.Current.Name),
                (LocalizationService.T("Boot_Server"), server),
                (LocalizationService.T("Boot_Profiles"), vm.Servers.Count.ToString()),
                (LocalizationService.T("Boot_Refresh"), vm.SettingsModule.SelectedRefresh?.Label ?? string.Empty)
            ]);
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using VpsDesk.Application.Runtime;
using VpsDesk.Desktop.ViewModels;

namespace VpsDesk.Desktop.Views;

/// <summary>
/// Ciclo de vida de la telemetría compartido por todos los shells
/// (MainShell en escritorio, MobileShell en Android/iOS): refresco inicial al
/// mostrarse, auto-refresco según los ajustes y limpieza de la terminal al
/// descargarse. Vivía duplicado dentro de MainShell; al faltar en MobileShell
/// los medidores del Panel se quedaban en 0 % y sin tiempo de actividad.
/// </summary>
internal sealed class ShellTelemetryController
{
    // Listar contenedores cuesta bastante más que leer las métricas.
    private const int ContainerMinimumSeconds = 5;

    // El pulso es de 1 s; en cada uno se decide si toca leer, abrir la conexión en vivo o cerrarla.
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly bool _refreshOnActivation;
    private MainWindowViewModel? _viewModel;
    private IActivatableLifetime? _activatable;
    private DateTimeOffset _lastRefresh;
    private bool _inBackground;

    /// <param name="refreshOnActivation">
    /// En móvil la app se suspende y Android corta su red con la pantalla
    /// apagada; si un refresco falla ahí, el auto-refresco queda desactivado y
    /// nunca se recupera solo. Con esto vuelve a consultar cada vez que la app
    /// regresa a primer plano. En escritorio queda apagado para no lanzar una
    /// consulta SSH en cada cambio de ventana.
    /// </param>
    public ShellTelemetryController(bool refreshOnActivation = false)
    {
        _refreshOnActivation = refreshOnActivation;
        _timer.Tick += async (_, _) => await OnTickAsync();
    }

    public async Task StartAsync(object? dataContext)
    {
        if (dataContext is not MainWindowViewModel vm) return;

        _viewModel = vm;

        if (vm.RefreshCommand.CanExecute(null))
        {
            await vm.RefreshCommand.ExecuteAsync(null);
        }

        _lastRefresh = DateTimeOffset.UtcNow;
        _timer.Start();

        if (_refreshOnActivation && _activatable is null)
        {
            _activatable = Avalonia.Application.Current?.TryGetFeature<IActivatableLifetime>();
            if (_activatable is not null)
            {
                _activatable.Activated += OnActivated;
                _activatable.Deactivated += OnDeactivated;
            }
        }
    }

    public async Task StopAsync()
    {
        _timer.Stop();
        if (_activatable is not null)
        {
            _activatable.Activated -= OnActivated;
            _activatable.Deactivated -= OnDeactivated;
            _activatable = null;
        }

        if (_viewModel is null) return;

        _viewModel.StopMetricsStream();
        await _viewModel.DisposeTerminalAsync();
        _viewModel = null;
    }

    // Con la app en segundo plano o la pantalla apagada Android corta la red: seguir sondeando solo
    // produce fallos y reconexiones inútiles (y gasta batería y datos). Salvo que se desactive en
    // Ajustes, se pausa y al volver a primer plano se reanuda con una consulta inmediata.
    private void OnDeactivated(object? sender, ActivatedEventArgs e)
        => Dispatcher.UIThread.Post(() =>
        {
            _inBackground = true;
            if (_viewModel is not { } vm || !vm.SettingsModule.PauseRefreshInBackground) return;

            _timer.Stop();
            vm.StopMetricsStream();
        });

    private void OnActivated(object? sender, ActivatedEventArgs e)
        => Dispatcher.UIThread.Post(async () =>
        {
            _inBackground = false;
            if (_viewModel is not { } vm) return;

            _timer.Start();

            if (EffectiveSeconds(vm) == 0) return;

            // El sondeo periódico ya se bloquea solo mientras hay uno en curso y tolera fallos
            // puntuales: justo al volver la red puede tardar unos segundos en estar lista.
            _lastRefresh = DateTimeOffset.UtcNow;
            await vm.RefreshPeriodicAsync();
        });

    private async Task OnTickAsync()
    {
        if (_viewModel is not { } vm) return;

        var paused = vm.SettingsModule.PauseRefreshInBackground && (_inBackground || IsMinimized());
        var seconds = paused ? 0 : EffectiveSeconds(vm);

        if (vm.IsDashboardPage && vm.AutoRefreshEnabled && RefreshPolicy.UsesStream(seconds))
        {
            vm.EnsureMetricsStream(seconds);
            return;
        }

        vm.StopMetricsStream();
        if (seconds == 0) return;
        if (vm.IsContainersPage) seconds = Math.Max(seconds, ContainerMinimumSeconds);

        // Margen de medio pulso para que 5 s no acaben siendo 6.
        var now = DateTimeOffset.UtcNow;
        if (now - _lastRefresh < TimeSpan.FromSeconds(seconds - 0.5)) return;

        if (vm.IsDashboardPage
            && vm.AutoRefreshEnabled
            && vm.RefreshCommand.CanExecute(null))
        {
            _lastRefresh = now;
            await vm.RefreshPeriodicAsync();
        }
        else if (vm.IsContainersPage
                 && vm.ContainerModule.AutoRefreshEnabled
                 && vm.ContainerModule.RefreshCommand.CanExecute(null))
        {
            _lastRefresh = now;
            await vm.ContainerModule.RefreshCommand.ExecuteAsync(null);
        }
    }

    private static int EffectiveSeconds(MainWindowViewModel vm)
    {
        var settings = vm.SettingsModule.CurrentSettings;
        return RefreshPolicy.EffectiveSeconds(
            settings.RefreshIntervalSeconds,
            settings.MeteredRefreshSeconds,
            DataSaverPolicy.IsMeteredSafe());
    }

    private static bool IsMinimized()
        => Avalonia.Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime
        {
            MainWindow.WindowState: WindowState.Minimized
        };
}

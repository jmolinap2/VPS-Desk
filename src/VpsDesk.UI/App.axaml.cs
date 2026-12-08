using System.Globalization;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using VpsDesk.Application.Deployments;
using VpsDesk.Application.Logging;
using VpsDesk.Application.Updates;
using VpsDesk.Desktop.Localization;
using VpsDesk.Desktop.Services;
using VpsDesk.Desktop.Themes;
using VpsDesk.Desktop.ViewModels;
using VpsDesk.Desktop.Views;
using VpsDesk.Infrastructure.AppBackups;
using VpsDesk.Infrastructure.Deployments;
using VpsDesk.Infrastructure.Docker;
using VpsDesk.Infrastructure.Logs;
using VpsDesk.Infrastructure.Monitoring;
using VpsDesk.Infrastructure.Persistence;
using VpsDesk.Infrastructure.Snapshots;
using VpsDesk.Infrastructure.Security;
using VpsDesk.Infrastructure.Ssh;
using VpsDesk.Infrastructure.Storage;
using VpsDesk.Infrastructure.Updates;

namespace VpsDesk.Desktop;

public partial class App : Avalonia.Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        LocalizationService.Current.Initialize(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        switch (ApplicationLifetime)
        {
            case IClassicDesktopStyleApplicationLifetime desktop:
                desktop.MainWindow = new MainWindow { DataContext = ComposeMainWindowViewModel() };
                break;

            // Plataformas de "single view" (Android, iOS, navegador): no hay
            // Window, solo una raíz visual. MainView envuelve el mismo
            // MainShell que usa el escritorio.
            case ISingleViewApplicationLifetime singleView:
                singleView.MainView = new MainView { DataContext = ComposeMainWindowViewModel() };
                break;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private MainWindowViewModel ComposeMainWindowViewModel()
    {
        var appSettingsStore = new AppSettingsStore();
        var appSettings = appSettingsStore.Load();
        ApplyLanguagePreference(appSettings.Language);
        ThemeService.Apply(this, appSettings);

        var bootstrap = BootstrapServerProfileLoader.Load();
        var store = new ServerProfileStore();
        StartActivityLog();
        var deploymentProfileStore = new DeploymentProfileStore();
        var projectWorkspaceStore = new ProjectWorkspaceStore();
        var operationHistoryStore = new SqliteOperationHistoryStore();
        var ssh = new SshNetCommandExecutor();
        var terminal = new SshNetInteractiveTerminalService();
        var probe = new LinuxServerProbeService(ssh);
        var containers = new DockerContainerService(ssh);
        var logs = new LinuxRemoteLogService(ssh);
        var storage = new LinuxStorageService(ssh);
        var files = new SftpRemoteFileService();
        var preflight = new DeploymentPreflightService(ssh);
        var deployment = new ComposeDeploymentService(ssh);
        var gitUpdate = new GitRepositoryUpdateService(ssh);
        var discovery = new DeploymentDiscoveryService(ssh);
        var recipes = new RemoteProjectRecipeService(ssh);
        var postDeployVerification = new PostDeployVerificationService(ssh);
        var security = new LinuxSecurityAuditService(ssh);

        var viewModel = new MainWindowViewModel(probe, store, bootstrap);
        viewModel.InitializeNavigationState();
        LocalizationService.Current.CultureChanged += (_, _) => viewModel.RefreshLocalization();
        viewModel.InitializeActivity(operationHistoryStore);
        viewModel.InitializeContainers(containers);
        viewModel.InitializeDeployments(
            preflight,
            deployment,
            gitUpdate,
            discovery,
            postDeployVerification,
            deploymentProfileStore,
            operationHistoryStore,
            bootstrap.Profile,
            bootstrap.RemoteRepositoryPath,
            bootstrap.ComposeFile);
        viewModel.DeploymentsModule.InitializeProjectRecipes(recipes);
        viewModel.InitializeSnapshots(new HostingerVpsSnapshotService(bootstrap.HostingerApiToken, bootstrap.HostingerVirtualMachineId));
        viewModel.InitializeAppBackups(new SshAppBackupService(ssh));
        viewModel.InitializeProjects(discovery, recipes, projectWorkspaceStore, deploymentProfileStore);
        viewModel.InitializeLogs(containers, logs);
        viewModel.InitializeStorage(storage);
        viewModel.InitializeFiles(files);
        viewModel.InitializeSecurity(security);
        viewModel.InitializeTerminal(terminal);
        var updates = new UpdatesViewModel(AppUpdatePlatform.Current, new AppUpdateService());
        viewModel.InitializeSettings(appSettingsStore, appSettings, ApplyLanguagePreference, updates,
            settings => ThemeService.Apply(this, settings));
        // Consulta en segundo plano al abrir; solo avisa si hay una versión más nueva.
        updates.IsIdle = () => !viewModel.DeploymentsModule.IsDeploymentRunning;
        _ = updates.CheckOnStartupAsync();
        return viewModel;
    }

    /// <summary>
    /// Activa el registro de actividad y anota los errores que nadie capturó, para que un cierre o un fallo
    /// inesperado deje rastro que se pueda exportar desde Ajustes.
    /// </summary>
    private static void StartActivityLog()
    {
        ActivityLog.Initialize();
        ActivityLog.Info("app", $"VPS Desk {typeof(App).Assembly.GetName().Version?.ToString(3)} iniciado");
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            ActivityLog.Error("app", "error no controlado: " + (args.ExceptionObject as Exception)?.Message);
        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            ActivityLog.Error("app", "error en una tarea sin esperar: " + args.Exception.GetBaseException().Message);
            args.SetObserved();
        };
    }

    private void ApplyLanguagePreference(string preference)
    {
        var culture = preference switch
        {
            "es-ES" => "es-ES",
            "en-US" => "en-US",
            _ => CultureInfo.InstalledUICulture.Name
        };
        LocalizationService.Current.ApplyCulture(this, culture);
    }
}

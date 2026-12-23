using VpsDesk.Desktop.Localization;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VpsDesk.Application.Abstractions;
using VpsDesk.Desktop.Services;
using VpsDesk.Domain.Servers;
using VpsDesk.Domain.Telemetry;

namespace VpsDesk.Desktop.ViewModels;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly IServerProbeService _probe;
    private readonly ServerProfileStore _store;
    private ServerProfile? _server;
    private string? _activeSecret;
    private Guid? _editingServerId;

    public ObservableCollection<ServerProfile> Servers { get; } = new();
    public ObservableCollection<double> CpuSeries { get; } = new();
    public ObservableCollection<double> MemorySeries { get; } = new();

    public IReadOnlyList<string> AuthenticationOptions { get; } = ["PrivateKey", "Password"];
    public IReadOnlyList<string> EnvironmentOptions { get; } = ["Development", "Staging", "Production"];

    [ObservableProperty] private string _selectedServerName = LocalizationService.T("Common_NoServerSelected");
    [ObservableProperty] private string _connectionStatus = "Not checked";
    [ObservableProperty] private string _compatibilityLabel = LocalizationService.T("Compat_Unknown");
    [ObservableProperty] private string _dockerStatus = "Unknown";
    [ObservableProperty] private string _nginxStatus = "Unknown";
    [ObservableProperty] private string _lastChecked = LocalizationService.T("Common_Never");
    [ObservableProperty] private string _loadSummary = LocalizationService.T("Dashboard_Load") + " -- / -- / --";
    [ObservableProperty] private string _memorySummary = LocalizationService.T("Dashboard_AwaitingData");
    [ObservableProperty] private string _networkSummary = "RX / TX --";
    [ObservableProperty] private string _statusMessage = "Ready";
    [ObservableProperty] private double _cpuUsage;
    [ObservableProperty] private double _memoryUsage;
    [ObservableProperty] private double _diskUsage;
    [ObservableProperty] private string _uptime = "--";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RefreshCommand))]
    private bool _isRefreshing;

    [ObservableProperty] private bool _autoRefreshEnabled;
    [ObservableProperty] private string _selectedPage = "Dashboard";
    [ObservableProperty] private string _headerTitle = "Dashboard";
    [ObservableProperty] private string _headerSubtitle = "Overview of the selected Linux VPS";
    [ObservableProperty] private ServerProfile? _selectedServerInList;

    [ObservableProperty] private string _editorName = string.Empty;
    [ObservableProperty] private string _editorHost = string.Empty;
    [ObservableProperty] private int _editorPort = 22;
    [ObservableProperty] private string _editorUsername = "root";
    [ObservableProperty] private string _editorAuthenticationType = "PrivateKey";
    [ObservableProperty] private string _editorPrivateKeyPath = string.Empty;
    [ObservableProperty] private string _editorSecret = string.Empty;
    [ObservableProperty] private string _editorProvider = "Hostinger";
    [ObservableProperty] private string _editorEnvironment = "Production";
    [ObservableProperty] private string _editorHostKeyFingerprint = string.Empty;
    [ObservableProperty] private bool _isTestingServer;

    // Resultado de la ultima prueba de conexion. La vista movil los usa para pintar el aviso
    // dentro de la hoja del formulario (la tarjeta de estado de la pagina queda tapada).
    [ObservableProperty] private bool _serverTestSucceeded;
    [ObservableProperty] private bool _serverTestFailed;
    [ObservableProperty] private string _serverEditorMessage = LocalizationService.T("Servers_SecretsNote");

    public bool IsDashboardPage => SelectedPage == "Dashboard";
    public bool IsServersPage => SelectedPage == "Servers";
    public bool IsPlaceholderPage => !IsDashboardPage && !IsServersPage;

    public MainWindowViewModel(
        IServerProbeService probe,
        ServerProfileStore store,
        BootstrapServerContext bootstrap)
    {
        _probe = probe;
        _store = store;

        var snapshot = store.Load();
        foreach (var server in snapshot.Servers)
        {
            Servers.Add(server);
        }

        if (Servers.Count == 0 && bootstrap.Profile != null)
        {
            Servers.Add(bootstrap.Profile);
            _activeSecret = bootstrap.Secret;
            store.Save(Servers, bootstrap.Profile.Id);
        }

        _server = snapshot.SelectedServerId is Guid selectedId
            ? Servers.FirstOrDefault(x => x.Id == selectedId)
            : Servers.FirstOrDefault();

        if (_server == null && bootstrap.Profile != null)
        {
            _server = Servers.FirstOrDefault(x => x.Id == bootstrap.Profile.Id) ?? bootstrap.Profile;
            _activeSecret = bootstrap.Secret;
        }
        else if (_server?.Id == bootstrap.Profile?.Id || MatchesBootstrapConnection(_server, bootstrap.Profile))
        {
            _activeSecret = bootstrap.Secret;
        }

        if (_server != null)
        {
            SelectedServerName = _server.Name;
            CompatibilityLabel = ProviderPendingLabel(_server);
            SelectedServerInList = _server;
            LoadEditor(_server);
        }

        if (!string.IsNullOrWhiteSpace(bootstrap.Warning) && _server == null)
        {
            StatusMessage = bootstrap.Warning;
        }

        for (var i = 0; i < 30; i++)
        {
            CpuSeries.Add(0);
            MemorySeries.Add(0);
        }
    }

    private static bool MatchesBootstrapConnection(ServerProfile? profile, ServerProfile? bootstrap)
        => profile != null
           && bootstrap != null
           && string.Equals(profile.Host, bootstrap.Host, StringComparison.OrdinalIgnoreCase)
           && profile.Port == bootstrap.Port
           && string.Equals(profile.Username, bootstrap.Username, StringComparison.Ordinal)
           && profile.AuthenticationType == bootstrap.AuthenticationType;

    partial void OnSelectedPageChanged(string value)
    {
        OnPropertyChanged(nameof(IsDashboardPage));
        OnPropertyChanged(nameof(IsServersPage));
        OnPropertyChanged(nameof(IsPlaceholderPage));
    }

    partial void OnSelectedServerInListChanged(ServerProfile? value)
    {
        if (value != null)
        {
            LoadEditor(value);
        }
    }

    [RelayCommand]
    private void Navigate(string? page)
    {
        if (string.IsNullOrWhiteSpace(page)) return;
        SelectedPage = page;
        HeaderTitle = page;
        HeaderSubtitle = page switch
        {
            "Servers" => "Manage Linux VPS connection profiles",
            "Dashboard" => "Overview of the selected Linux VPS",
            "Containers" => "Docker and Compose operations",
            "Deployments" => "Safe application deployment workflows",
            "Backups" => "Application backups and full VPS recovery",
            "Logs" => "Docker, system and application logs",
            "Storage" => "Disk, images, volumes and large directories",
            "Files" => "Secure SFTP file operations",
            "Terminal" => "Interactive SSH administration",
            "Security" => "Server hardening and exposure checks",
            "Settings" => "VPS Desk preferences and local security",
            _ => "VPS Desk"
        };
    }

    [RelayCommand]
    private void NewServer()
    {
        _editingServerId = null;
        SelectedServerInList = null;
        EditorName = string.Empty;
        EditorHost = string.Empty;
        EditorPort = 22;
        EditorUsername = "root";
        EditorAuthenticationType = "PrivateKey";
        EditorPrivateKeyPath = string.Empty;
        EditorSecret = string.Empty;
        EditorProvider = "Hostinger";
        EditorEnvironment = "Production";
        EditorHostKeyFingerprint = string.Empty;
        ServerEditorMessage = "Crea un perfil. Las contraseñas y passphrases solo duran mientras la app está abierta.";
    }

    [RelayCommand]
    private void SaveServer()
    {
        var id = _editingServerId ?? Guid.NewGuid();
        if (!TryBuildEditorProfile(id, out var profile, out var error))
        {
            ServerEditorMessage = error;
            Toast.Warning(error, "No se pudo guardar el perfil");
            return;
        }

        var existing = Servers.FirstOrDefault(x => x.Id == id);
        if (existing == null)
        {
            Servers.Add(profile!);
        }
        else
        {
            var index = Servers.IndexOf(existing);
            Servers[index] = profile!;
            if (_server?.Id == id)
            {
                _server = profile;
                ApplyActiveServerHeader();
            }
        }

        _editingServerId = id;
        SelectedServerInList = profile;
        _store.Save(Servers, _server?.Id);
        if (string.IsNullOrWhiteSpace(profile!.HostKeyFingerprintSha256))
        {
            ServerEditorMessage = "Perfil guardado en este equipo. La contraseña/passphrase no se guarda. Añade la huella SHA256 del servidor para fijar su identidad.";
            Toast.Warning("Perfil guardado, pero sin huella SHA256 del servidor: la conexión no verificará su identidad.", "Perfil guardado");
        }
        else
        {
            ServerEditorMessage = "Perfil guardado en este equipo con huella SSH fijada. La contraseña/passphrase no se guarda.";
            Toast.Success($"«{profile.Name}» se guardó con la huella SSH fijada.", "Perfil guardado");
        }
    }

    [RelayCommand]
    private async Task TestServerAsync()
    {
        var id = _editingServerId ?? Guid.NewGuid();
        ServerTestSucceeded = false;
        ServerTestFailed = false;
        if (!TryBuildEditorProfile(id, out var profile, out var error))
        {
            ServerEditorMessage = error;
            ServerTestFailed = true;
            Toast.Warning(error, "Revisa el perfil");
            return;
        }

        IsTestingServer = true;
        ServerEditorMessage = "Probando la conexión SSH y las capacidades de Linux...";
        try
        {
            var secret = string.IsNullOrWhiteSpace(EditorSecret) ? null : EditorSecret;
            var result = await _probe.CheckCompatibilityAsync(profile!, secret);
            var ssh = result.Capabilities.FirstOrDefault(x => x.Capability == ServerCapability.Ssh);
            if (ssh?.Available != true)
            {
                var detail = ssh?.Detail ?? "conexión o autenticación rechazada";
                ServerEditorMessage = $"Falló la conexión SSH: {detail}";
                ServerTestFailed = true;
                Toast.Error(detail, "No se pudo conectar por SSH");
                return;
            }

            var detected = result.Capabilities
                .Where(x => x.Available && x.Capability is not ServerCapability.Ssh and not ServerCapability.Linux)
                .Select(x => x.Capability.ToString())
                .ToArray();

            ServerEditorMessage = $"Conexión correcta · {result.Distribution ?? "Linux"} · {result.Level} · " +
                                  (detected.Length == 0 ? "solo SSH básico" : string.Join(", ", detected));
            ServerTestSucceeded = true;
            Toast.Success($"{result.Distribution ?? "Linux"} · {(detected.Length == 0 ? "solo SSH básico" : string.Join(", ", detected))}", "Conexión correcta");
        }
        catch (Exception ex)
        {
            var friendly = UserFacingErrors.Describe(ex);
            ServerEditorMessage = $"No se pudo probar la conexión: {friendly}";
            ServerTestFailed = true;
            Toast.Error(friendly, "No se pudo probar la conexión");
        }
        finally
        {
            IsTestingServer = false;
        }
    }

    [RelayCommand]
    private void DeleteServer()
    {
        if (SelectedServerInList == null) return;
        var deleting = SelectedServerInList;
        Servers.Remove(deleting);
        _deploymentsModule?.RemoveForServer(deleting.Id);
        SelectedServerInList = null;

        if (_server?.Id == deleting.Id)
        {
            _server = Servers.FirstOrDefault();
            _activeSecret = null;
            AutoRefreshEnabled = false;
            ApplyActiveServerHeader();
        }

        _store.Save(Servers, _server?.Id);
        NewServer();
        ServerEditorMessage = "Perfil eliminado.";
        Toast.Info($"Se eliminó el perfil «{deleting.Name}».", "Perfil eliminado");
    }

    [RelayCommand]
    private void ActivateServer()
    {
        if (SelectedServerInList == null)
        {
            ServerEditorMessage = "Selecciona primero un servidor guardado.";
            Toast.Warning("Selecciona primero un servidor guardado.", "Ningún servidor seleccionado");
            return;
        }

        _server = SelectedServerInList;
        _activeSecret = string.IsNullOrWhiteSpace(EditorSecret) ? null : EditorSecret;
        AutoRefreshEnabled = false;
        _cachedCompatibility = null;
        _consecutiveProbeFailures = 0;
        _store.Save(Servers, _server.Id);
        ApplyActiveServerHeader();
        SelectedPage = "Dashboard";
        HeaderTitle = "Dashboard";
        HeaderSubtitle = "Overview of the selected Linux VPS";
        StatusMessage = LocalizationService.T("Dashboard_Activated");
        Toast.Success($"«{_server.Name}» es ahora el servidor activo. Pulsa Actualizar para comprobar la conexión.", "Servidor activado");
        RefreshCommand.NotifyCanExecuteChanged();
    }

    private bool CanRefresh() => !IsRefreshing && _server != null;

    // La compatibilidad (distro, docker, git, nginx...) casi nunca cambia: se comprueba al abrir,
    // al pulsar Actualizar o cuando caduca esta caché, no en cada tick del temporizador. Así un
    // refresco periódico abre UNA conexión SSH en lugar de dos y no ejecuta ~10 comandos remotos.
    private static readonly TimeSpan CompatibilityCacheLifetime = TimeSpan.FromMinutes(10);

    // Un fallo aislado del sondeo periódico (cambio de red, pantalla apagada, pérdida de señal)
    // no debe marcar el servidor como caído ni parar el auto-refresco: se reintenta.
    private const int ProbeFailuresBeforeOffline = 3;

    private CompatibilitySnapshot? _cachedCompatibility;
    private Guid _cachedCompatibilityServerId;
    private DateTimeOffset _cachedCompatibilityAt;
    private int _consecutiveProbeFailures;

    /// <summary>Actualizar pulsado por el usuario: comprobación completa y errores visibles.</summary>
    [RelayCommand(CanExecute = nameof(CanRefresh))]
    public Task RefreshAsync() => RefreshCoreAsync(periodic: false);

    /// <summary>Sondeo del temporizador: una conexión, compatibilidad en caché, tolerante a fallos puntuales.</summary>
    public async Task RefreshPeriodicAsync()
    {
        if (!CanRefresh()) return;
        await RefreshCoreAsync(periodic: true);
    }

    private async Task RefreshCoreAsync(bool periodic)
    {
        if (_server == null) return;

        var server = _server;
        var secret = _activeSecret;
        var checkingMetrics = false;
        IsRefreshing = true;
        if (!periodic) StatusMessage = LocalizationService.T("Dashboard_Checking");

        try
        {
            var cacheValid = periodic
                && _cachedCompatibility is not null
                && _cachedCompatibilityServerId == _server.Id
                && DateTimeOffset.UtcNow - _cachedCompatibilityAt < CompatibilityCacheLifetime;

            var compatibility = cacheValid
                ? _cachedCompatibility!
                : await _probe.CheckCompatibilityAsync(server, secret);
            if (!ReferenceEquals(_server, server)) return;
            var ssh = compatibility.Capabilities.FirstOrDefault(x => x.Capability == ServerCapability.Ssh);

            if (ssh?.Available != true)
            {
                _cachedCompatibility = null;
                HandleProbeFailure(periodic, ssh?.Detail ?? "SSH connection failed.", ssh?.Detail ?? "No hubo respuesta SSH del servidor.", "Servidor sin conexión");
                return;
            }

            if (!cacheValid)
            {
                _cachedCompatibility = compatibility;
                _cachedCompatibilityServerId = _server.Id;
                _cachedCompatibilityAt = DateTimeOffset.UtcNow;
            }

            if (!cacheValid)
            {
                _consecutiveProbeFailures = 0;
                ConnectionStatus = "SSH Online";
            }
            CompatibilityLabel = compatibility.Level switch
            {
                CompatibilityLevel.Certified => $"{_server.ProviderLabel?.ToUpperInvariant()} · CERTIFIED",
                CompatibilityLevel.Compatible => LocalizationService.T("Compat_Compatible"),
                CompatibilityLevel.Partial => LocalizationService.T("Compat_Partial"),
                CompatibilityLevel.Unsupported => LocalizationService.T("Compat_Unsupported"),
                _ => LocalizationService.T("Compat_Unknown")
            };

            DockerStatus = CapabilityText(compatibility, ServerCapability.Docker);
            NginxStatus = CapabilityText(compatibility, ServerCapability.Nginx);

            if (!periodic) StatusMessage = LocalizationService.T("Dashboard_Reading");
            checkingMetrics = true;
            var metrics = await _probe.ReadMetricsAsync(server, secret);
            if (!ReferenceEquals(_server, server)) return;
            ConnectionStatus = "SSH Online";

            ApplyMetrics(metrics);

            _consecutiveProbeFailures = 0;
            AutoRefreshEnabled = true;
            LastChecked = DateTimeOffset.Now.ToString("HH:mm:ss");
            StatusMessage = compatibility.Distribution is { Length: > 0 }
                ? $"{compatibility.Distribution} · {compatibility.Kernel}"
                : "Telemetry updated.";
        }
        catch (Exception ex)
        {
            if (!ReferenceEquals(_server, server)) return;
            var friendly = UserFacingErrors.Describe(ex);
            if (checkingMetrics)
            {
                // Un comando de métricas lento o fallido no demuestra que SSH esté caído.
                // Invalidar la caché obliga al siguiente intento a comprobar SSH de nuevo.
                _cachedCompatibility = null;
                AutoRefreshEnabled = true;
                ConnectionStatus = "Reconectando...";
                StatusMessage = $"No se pudieron actualizar las métricas: {friendly}. Se volverá a comprobar la conexión.";
                if (!periodic) Toast.Error(friendly, "No se pudieron actualizar las métricas");
            }
            else HandleProbeFailure(periodic, friendly, friendly, "No se pudo actualizar el servidor");
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    private void ApplyMetrics(ServerMetrics metrics)
    {
        _latestResourceMetrics = metrics;
        CpuUsage = Math.Clamp(metrics.CpuUsagePercent, 0, 100);
        MemoryUsage = Math.Clamp(metrics.MemoryUsagePercent, 0, 100);
        DiskUsage = Math.Clamp(metrics.DiskUsagePercent, 0, 100);
        Uptime = FormatUptime(metrics.Uptime);
        LoadSummary = $"{LocalizationService.T("Dashboard_Load")} {metrics.Load1:F2} / {metrics.Load5:F2} / {metrics.Load15:F2}";
        MemorySummary = $"{FormatBytes(metrics.MemoryUsedBytes)} / {FormatBytes(metrics.MemoryTotalBytes)}";
        NetworkSummary = $"RX {FormatRate(metrics.NetworkRxBytesPerSecond)} · TX {FormatRate(metrics.NetworkTxBytesPerSecond)}";

        Push(CpuSeries, CpuUsage, 60);
        Push(MemorySeries, MemoryUsage, 60);
    }

    /// <summary>
    /// Fallo del sondeo. Manual: se muestra al instante. Periódico: se reintenta en silencio y solo
    /// tras <see cref="ProbeFailuresBeforeOffline"/> fallos seguidos se declara sin conexión.
    /// </summary>
    private void HandleProbeFailure(bool periodic, string statusDetail, string toastDetail, string toastTitle)
    {
        _consecutiveProbeFailures++;
        LastChecked = DateTimeOffset.Now.ToString("HH:mm:ss");

        if (periodic && _consecutiveProbeFailures < ProbeFailuresBeforeOffline)
        {
            ConnectionStatus = "Reconectando...";
            StatusMessage = $"Sin respuesta del servidor (intento {_consecutiveProbeFailures} de {ProbeFailuresBeforeOffline}). Se reintentará solo.";
            return;
        }

        _cachedCompatibility = null;
        AutoRefreshEnabled = true;
        ConnectionStatus = "SSH Offline";
        StatusMessage = statusDetail;
        if (!periodic || _consecutiveProbeFailures == ProbeFailuresBeforeOffline)
            Toast.Error(toastDetail, toastTitle);
    }

    private bool TryBuildEditorProfile(Guid id, out ServerProfile? profile, out string error)
    {
        profile = null;
        error = string.Empty;

        if (string.IsNullOrWhiteSpace(EditorName) || string.IsNullOrWhiteSpace(EditorHost) || string.IsNullOrWhiteSpace(EditorUsername))
        {
            error = "Faltan datos: nombre, host y usuario son obligatorios.";
            return false;
        }

        if (EditorPort is < 1 or > 65535)
        {
            error = "El puerto SSH debe estar entre 1 y 65535.";
            return false;
        }

        if (!Enum.TryParse<SshAuthenticationType>(EditorAuthenticationType, out var auth) || auth == SshAuthenticationType.Agent)
        {
            auth = SshAuthenticationType.PrivateKey;
        }

        if (!Enum.TryParse<ServerEnvironment>(EditorEnvironment, out var environment))
        {
            environment = ServerEnvironment.Production;
        }

        if (auth == SshAuthenticationType.PrivateKey && string.IsNullOrWhiteSpace(EditorPrivateKeyPath))
        {
            error = "Indica la ruta de la clave privada para autenticar con clave.";
            return false;
        }

        profile = new ServerProfile(
            id,
            EditorName.Trim(),
            EditorHost.Trim(),
            EditorPort,
            EditorUsername.Trim(),
            auth,
            auth == SshAuthenticationType.PrivateKey ? EditorPrivateKeyPath.Trim() : null,
            null,
            string.IsNullOrWhiteSpace(EditorProvider) ? null : EditorProvider.Trim(),
            environment,
            [],
            string.IsNullOrWhiteSpace(EditorHostKeyFingerprint) ? null : EditorHostKeyFingerprint.Trim());
        return true;
    }

    private void LoadEditor(ServerProfile server)
    {
        ServerTestSucceeded = false;
        ServerTestFailed = false;
        _editingServerId = server.Id;
        EditorName = server.Name;
        EditorHost = server.Host;
        EditorPort = server.Port;
        EditorUsername = server.Username;
        EditorAuthenticationType = server.AuthenticationType.ToString();
        EditorPrivateKeyPath = server.PrivateKeyPath ?? string.Empty;
        EditorSecret = server.Id == _server?.Id ? _activeSecret ?? string.Empty : string.Empty;
        EditorProvider = server.ProviderLabel ?? string.Empty;
        EditorEnvironment = server.Environment.ToString();
        EditorHostKeyFingerprint = server.HostKeyFingerprintSha256 ?? string.Empty;
        ServerEditorMessage = "Edita, prueba, guarda o usa este perfil. Los secretos no se guardan.";
    }

    /// <summary>Perfil en uso: la lista de servidores lo marca con «En uso».</summary>
    public Guid? ActiveServerId => _server?.Id;

    private void ApplyActiveServerHeader()
    {
        OnPropertyChanged(nameof(ActiveServerId));

        if (_server == null)
        {
            SelectedServerName = LocalizationService.T("Common_NoServerSelected");
            ConnectionStatus = "Offline";
            CompatibilityLabel = LocalizationService.T("Compat_Unknown");
            return;
        }

        SelectedServerName = _server.Name;
        ConnectionStatus = "Not checked";
        CompatibilityLabel = ProviderPendingLabel(_server);
    }

    private static string ProviderPendingLabel(ServerProfile server)
        => (string.Equals(server.ProviderLabel, "Hostinger", StringComparison.OrdinalIgnoreCase) ? "HOSTINGER" : "LINUX")
            + " · " + LocalizationService.T("Compat_Pending");

    private static string CapabilityText(CompatibilitySnapshot snapshot, ServerCapability capability)
    {
        var result = snapshot.Capabilities.FirstOrDefault(x => x.Capability == capability);
        if (result == null || !result.Available) return "Unavailable";
        return string.IsNullOrWhiteSpace(result.Version) ? "Available" : result.Version;
    }

    private static void Push(ObservableCollection<double> series, double value, int max)
    {
        series.Add(value);
        while (series.Count > max) series.RemoveAt(0);
    }

    private static string FormatUptime(TimeSpan uptime)
    {
        if (uptime.TotalDays >= 1) return $"{(int)uptime.TotalDays}d {uptime.Hours}h";
        if (uptime.TotalHours >= 1) return $"{(int)uptime.TotalHours}h {uptime.Minutes}m";
        return $"{Math.Max(0, uptime.Minutes)}m";
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "0 B";
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var value = (double)bytes;
        var index = 0;
        while (value >= 1024 && index < units.Length - 1)
        {
            value /= 1024;
            index++;
        }

        return $"{value:F1} {units[index]}";
    }

    private static string FormatRate(double bytesPerSecond) => $"{FormatBytes((long)Math.Max(0, bytesPerSecond))}/s";
}

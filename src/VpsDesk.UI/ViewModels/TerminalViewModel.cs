using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VpsDesk.Application.Abstractions;
using VpsDesk.Application.Terminal;
using VpsDesk.Domain.Servers;
using VpsDesk.Desktop.Services;

namespace VpsDesk.Desktop.ViewModels;

public partial class TerminalViewModel : ObservableObject, IAsyncDisposable
{
    private readonly IInteractiveTerminalService _terminalService;
    private readonly Func<ServerProfile?> _serverAccessor;
    private readonly Func<string?> _secretAccessor;
    private IInteractiveTerminalSession? _session;
    private readonly List<string> _history = [];
    private int _historyIndex;
    private string? _pendingMultilineCommand;
    private long _lastCommandMark = -1;
    private bool _statusIsError;

    [ObservableProperty] private bool _hasOutput;
    [ObservableProperty] private bool _hasLastCommand;
    [ObservableProperty] private string _commandText = string.Empty;
    [ObservableProperty] private string _statusMessage = "Terminal desconectado.";
    [ObservableProperty] private bool _isConnected;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _hasPendingMultilinePaste;
    [ObservableProperty] private string _pendingMultilineMessage = string.Empty;
    [ObservableProperty] private int _fontSize = 14;
    [ObservableProperty] private int _scrollbackLines = 5000;
    [ObservableProperty] private bool _confirmMultilinePaste = true;

    /// <summary>La salida con sus colores. La vista la dibuja cuando llega <see cref="OutputChanged"/>.</summary>
    public AnsiTerminalBuffer Output { get; } = new();

    public event EventHandler? OutputChanged;

    /// <summary>Ficha del servidor que se imprime al conectar (con colores ANSI).</summary>
    public Func<ServerProfile, string>? ServerCard { get; set; }

    public bool IsProduction => _serverAccessor()?.Environment == ServerEnvironment.Production;
    public string ActiveServerLabel => _serverAccessor()?.Name ?? "Sin servidor activo";
    public bool CanSend => IsConnected && !IsBusy && !string.IsNullOrWhiteSpace(CommandText);

    public TerminalViewModel(
        IInteractiveTerminalService terminalService,
        Func<ServerProfile?> serverAccessor,
        Func<string?> secretAccessor)
    {
        _terminalService = terminalService;
        _serverAccessor = serverAccessor;
        _secretAccessor = secretAccessor;
    }

    partial void OnCommandTextChanged(string value)
    {
        SendCommand.NotifyCanExecuteChanged();
        // Un aviso de error viejo no debe quedarse pegado mientras se escribe otra cosa.
        if (_statusIsError)
        {
            _statusIsError = false;
            StatusMessage = IsConnected ? "Terminal conectada." : "Terminal desconectada.";
        }
    }

    /// <summary>Salida del último comando enviado, con su línea de comando; vacío si no hay.</summary>
    public string GetLastCommandOutput()
        => _lastCommandMark < 0 ? string.Empty : Output.ToPlainTextFrom(_lastCommandMark).TrimEnd();
    partial void OnIsConnectedChanged(bool value) => SendCommand.NotifyCanExecuteChanged();
    partial void OnIsBusyChanged(bool value) => SendCommand.NotifyCanExecuteChanged();

    public void ApplyPreferences(int fontSize, int scrollbackLines, bool confirmMultilinePaste)
    {
        FontSize = Math.Clamp(fontSize, 11, 22);
        ScrollbackLines = Math.Clamp(scrollbackLines, 1000, 20000);
        ConfirmMultilinePaste = confirmMultilinePaste;
        Output.MaxLines = ScrollbackLines;
        NotifyOutput();
    }

    public async Task ConnectIfNeededAsync()
    {
        if (!IsConnected && !IsBusy)
        {
            await ConnectAsync();
        }
    }

    [RelayCommand]
    public async Task ConnectAsync()
    {
        if (IsBusy || IsConnected) return;
        var server = _serverAccessor();
        if (server == null)
        {
            StatusMessage = "Selecciona un servidor activo antes de abrir la terminal.";
            return;
        }

        IsBusy = true;
        StatusMessage = $"Conectando a {server.Username}@{server.Host}:{server.Port}...";
        OnPropertyChanged(nameof(IsProduction));
        OnPropertyChanged(nameof(ActiveServerLabel));

        try
        {
            await DisconnectCoreAsync(clearStatus: false);
            _session = await _terminalService.ConnectAsync(
                server,
                _secretAccessor(),
                new TerminalSessionOptions());
            _session.OutputReceived += HandleOutputReceived;
            IsConnected = true;
            StatusMessage = $"Conectado a {server.Name}. La sesión no se registra en el historial de operaciones.";
            AppendOutput(ServerCard?.Invoke(server) ?? $"\r\n[SSH conectado a {server.Username}@{server.Host}]\r\n");
        }
        catch (Exception ex)
        {
            IsConnected = false;
            var friendly = UserFacingErrors.Describe(ex);
            StatusMessage = $"No se pudo abrir la terminal SSH: {friendly}";
            Toast.Error(friendly, "No se pudo abrir la terminal SSH");
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    public async Task DisconnectAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        try
        {
            await DisconnectCoreAsync(clearStatus: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSend))]
    public async Task SendAsync()
    {
        if (_session == null || !IsConnected) return;
        var command = CommandText;
        if (string.IsNullOrWhiteSpace(command)) return;

        var normalized = command.Replace("\r\n", "\n").Replace('\r', '\n');
        if (ConfirmMultilinePaste && normalized.Contains('\n'))
        {
            _pendingMultilineCommand = normalized;
            HasPendingMultilinePaste = true;
            var lineCount = normalized.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length;
            PendingMultilineMessage = $"Vas a enviar {lineCount} líneas al servidor. Revisa el contenido antes de continuar.";
            return;
        }

        await SendCoreAsync(normalized);
    }

    [RelayCommand]
    private async Task ConfirmMultilinePasteAsync()
    {
        if (string.IsNullOrWhiteSpace(_pendingMultilineCommand)) return;
        var command = _pendingMultilineCommand;
        CancelMultilinePaste();
        await SendCoreAsync(command);
    }

    [RelayCommand]
    private void CancelMultilinePaste()
    {
        _pendingMultilineCommand = null;
        HasPendingMultilinePaste = false;
        PendingMultilineMessage = string.Empty;
    }

    [RelayCommand]
    public async Task SendInterruptAsync()
    {
        if (_session == null || !IsConnected) return;
        try
        {
            await _session.WriteAsync("\u0003");
            StatusMessage = "Ctrl+C enviado a la sesión remota.";
        }
        catch (Exception ex)
        {
            var friendly = UserFacingErrors.Describe(ex);
            StatusMessage = $"No se pudo enviar Ctrl+C: {friendly}";
            _statusIsError = true;
            Toast.Error(friendly, "No se pudo enviar Ctrl+C");
            // Si la sesión ya no existe, que el estado lo diga en vez de seguir mostrando «Conectado».
            if (!_session.IsConnected) IsConnected = false;
        }
    }

    [RelayCommand]
    private void ClearTerminal()
    {
        HasLastCommand = false;
        Output.Clear();
        NotifyOutput();
        StatusMessage = IsConnected ? "Salida local limpiada; la sesión SSH sigue conectada." : "Salida local limpiada.";
    }

    public void NavigateHistory(int direction)
    {
        if (_history.Count == 0) return;
        _historyIndex = Math.Clamp(_historyIndex + direction, 0, _history.Count);
        CommandText = _historyIndex >= _history.Count ? string.Empty : _history[_historyIndex];
    }

    public async Task ResetForServerChangeAsync()
    {
        await DisconnectCoreAsync(clearStatus: false);
        HasLastCommand = false;
        Output.Clear();
        NotifyOutput();
        CommandText = string.Empty;
        _history.Clear();
        _historyIndex = 0;
        StatusMessage = "Servidor activo cambiado. Abre la terminal para conectar la nueva sesión.";
        OnPropertyChanged(nameof(IsProduction));
        OnPropertyChanged(nameof(ActiveServerLabel));
    }

    private async Task SendCoreAsync(string command)
    {
        if (_session == null || !IsConnected) return;

        try
        {
            var historyValue = command.Trim();
            if (historyValue.Length > 0 && (_history.Count == 0 || _history[^1] != historyValue))
            {
                _history.Add(historyValue);
            }
            _historyIndex = _history.Count;

            _lastCommandMark = Output.CurrentLineMark;
            await _session.WriteAsync(command.EndsWith('\n') ? command : command + "\n");
            HasLastCommand = true;
            CommandText = string.Empty;
            _statusIsError = false;
            StatusMessage = "Comando enviado.";
        }
        catch (Exception ex)
        {
            var friendly = UserFacingErrors.Describe(ex);
            StatusMessage = $"Error al enviar a la terminal: {friendly}";
            _statusIsError = true;
            Toast.Error(friendly, "Error al enviar a la terminal");
            IsConnected = _session.IsConnected;
        }
    }

    private void HandleOutputReceived(object? sender, TerminalOutputEventArgs e)
    {
        Dispatcher.UIThread.Post(() =>
        {
            AppendOutput(e.Text);
            if (_session is { IsConnected: false })
            {
                IsConnected = false;
                StatusMessage = "La sesión SSH terminó.";
            }
        });
    }

    private void AppendOutput(string text)
    {
        if (string.IsNullOrEmpty(text)) return;
        Output.Append(text);
        NotifyOutput();
    }

    private void NotifyOutput()
    {
        HasOutput = !Output.IsEmpty;
        OutputChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task DisconnectCoreAsync(bool clearStatus)
    {
        if (_session != null)
        {
            _session.OutputReceived -= HandleOutputReceived;
            await _session.DisposeAsync();
            _session = null;
        }
        IsConnected = false;
        if (clearStatus) StatusMessage = "Terminal desconectado.";
    }

    public async ValueTask DisposeAsync() => await DisconnectCoreAsync(clearStatus: false);
}

using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VpsDesk.Desktop.Services;

namespace VpsDesk.Desktop.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    private readonly AppSettingsStore _store;
    private readonly Action<string> _applyLanguage;
    private readonly Action<VpsDeskSettings> _applyAppearance;
    private bool _suppressPersistence;

    public IReadOnlyList<string> LanguageOptions { get; } = ["Sistema", "Español", "English"];
    public IReadOnlyList<int> TerminalScrollbackOptions { get; } = [1000, 2500, 5000, 10000, 20000];

    [ObservableProperty] private string _selectedLanguage = "Sistema";
    [ObservableProperty] private bool _backupBeforeRemoteSave = true;
    [ObservableProperty] private int _terminalFontSize = 14;
    [ObservableProperty] private int _terminalScrollbackLines = 5000;
    [ObservableProperty] private bool _confirmMultilineTerminalPaste = true;
    [ObservableProperty] private string _statusMessage = "Las preferencias se guardan localmente y no contienen credenciales.";
    [ObservableProperty] private string _backupStatus = "Aún no se ha creado ni restaurado una copia en esta sesión.";
    [ObservableProperty] private string _backupLog = string.Empty;
    [ObservableProperty] private bool _isBackupOperationRunning;
    [ObservableProperty] private bool _encryptLocalBackup;
    [ObservableProperty] private bool _includeBackupCredentials = true;

    public string SettingsPath => _store.SettingsPath;
    public string DataDirectory => Path.GetDirectoryName(_store.SettingsPath) ?? string.Empty;
    public VpsDeskSettings CurrentSettings => ToSettings();

    public event EventHandler? PreferencesChanged;

    public void BeginBackupOperation(string message)
    {
        BackupLog = $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}";
        IsBackupOperationRunning = true;
        SetBackupStatus(message);
    }

    public void EndBackupOperation() => IsBackupOperationRunning = false;

    public void SetBackupStatus(string message)
    {
        BackupStatus = message;
        StatusMessage = message;
    }

    public void AppendBackupLog(string message)
    {
        var line = $"[{DateTime.Now:HH:mm:ss}] {message}";
        BackupLog = string.IsNullOrEmpty(BackupLog) ? line : $"{BackupLog}{Environment.NewLine}{line}";
        SetBackupStatus(message);

        try
        {
            Directory.CreateDirectory(DataDirectory);
            File.AppendAllText(Path.Combine(DataDirectory, "backup-operations.log"), line + Environment.NewLine);
        }
        catch
        {
            // La bitácora visible sigue disponible aunque el disco no permita persistirla.
        }
    }

    /// <summary>Actualizaciones de la app (solo visibles en plataformas que las soportan).</summary>
    public UpdatesViewModel Updates { get; }

    /// <summary>Registro de actividad de la aplicación (ver, copiar, guardar, borrar).</summary>
    public ActivityLogViewModel Activity { get; } = new();

    public SettingsViewModel(
        AppSettingsStore store,
        VpsDeskSettings settings,
        Action<string> applyLanguage,
        UpdatesViewModel updates,
        Action<VpsDeskSettings> applyAppearance)
    {
        _store = store;
        Updates = updates;
        _applyLanguage = applyLanguage;
        _applyAppearance = applyAppearance;
        ApplySnapshot(settings);
    }

    partial void OnSelectedLanguageChanged(string value) => Persist(languageChanged: true);
    partial void OnBackupBeforeRemoteSaveChanged(bool value) => Persist();
    partial void OnTerminalFontSizeChanged(int value) => Persist();
    partial void OnTerminalScrollbackLinesChanged(int value) => Persist();
    partial void OnConfirmMultilineTerminalPasteChanged(bool value) => Persist();

    [RelayCommand]
    private void ResetDefaults()
    {
        ApplySnapshot(VpsDeskSettings.Default);
        Persist(languageChanged: true);
        _applyAppearance(ToSettings());
        StatusMessage = "Preferencias restablecidas a los valores predeterminados.";
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        try
        {
            Directory.CreateDirectory(DataDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = DataDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            var friendly = UserFacingErrors.Describe(ex);
            StatusMessage = $"No se pudo abrir la carpeta local: {friendly}";
            Toast.Error(friendly, "No se pudo abrir la carpeta local");
        }
    }

    private void ApplySnapshot(VpsDeskSettings settings)
    {
        _suppressPersistence = true;
        _preferences = settings;
        SelectedLanguage = settings.Language switch
        {
            "es-ES" => "Español",
            "en-US" => "English",
            _ => "Sistema"
        };
        BackupBeforeRemoteSave = settings.BackupBeforeRemoteSave;
        TerminalFontSize = settings.TerminalFontSize;
        TerminalScrollbackLines = settings.TerminalScrollbackLines;
        ConfirmMultilineTerminalPaste = settings.ConfirmMultilineTerminalPaste;
        _suppressPersistence = false;
        RefreshPreferenceBindings();
    }

    private void Persist(bool languageChanged = false)
    {
        if (_suppressPersistence) return;

        try
        {
            var settings = ToSettings();
            _store.Save(settings);
            if (languageChanged)
            {
                _applyLanguage(settings.Language);
                RefreshPreferenceBindings();
            }

            StatusMessage = "Preferencias guardadas localmente.";
            PreferencesChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception ex)
        {
            var friendly = UserFacingErrors.Describe(ex);
            StatusMessage = $"No se pudieron guardar las preferencias: {friendly}";
            Toast.Error(friendly, "No se pudieron guardar las preferencias");
        }
    }

    private VpsDeskSettings ToSettings()
        => _preferences with
        {
            Language = SelectedLanguage switch
            {
                "Español" => "es-ES",
                "English" => "en-US",
                _ => "system"
            },
            BackupBeforeRemoteSave = BackupBeforeRemoteSave,
            TerminalFontSize = TerminalFontSize,
            TerminalScrollbackLines = TerminalScrollbackLines,
            ConfirmMultilineTerminalPaste = ConfirmMultilineTerminalPaste
        };
}

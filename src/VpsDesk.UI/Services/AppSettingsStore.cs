using System.Text.Json;
using VpsDesk.Application.Runtime;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Desktop.Services;

public sealed record VpsDeskSettings(
    string Language,
    int RefreshIntervalSeconds,
    bool BackupBeforeRemoteSave,
    int TerminalFontSize,
    int TerminalScrollbackLines,
    bool ConfirmMultilineTerminalPaste)
{
    // Propiedades con valor inicial: un settings.json de una versión anterior se carga sin perder nada.
    public string Theme { get; init; } = "dark";
    public string ThemeMode { get; init; } = "dark";
    public string Accent { get; init; } = "auto";
    public string ButtonStyle { get; init; } = "auto";
    public string ButtonShape { get; init; } = "auto";
    public string Density { get; init; } = "normal";
    public string UiSize { get; init; } = "normal";
    public int MeteredRefreshSeconds { get; init; } = 30;
    public bool PauseRefreshInBackground { get; init; } = true;
    public bool StartupAnimation { get; init; } = true;
    public int WindowOpacity { get; init; } = 100;
    public int PanelOpacity { get; init; } = 100;
    public int BackgroundOpacity { get; init; } = 100;

    public static VpsDeskSettings Default { get; } = new(
        "system",
        10,
        true,
        14,
        5000,
        true);
}

public sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    public static IReadOnlyList<string> ButtonStyles { get; } = ["auto", "solid", "soft", "outline", "raised", "neon"];
    public static IReadOnlyList<string> ButtonShapes { get; } = ["auto", "sharp", "round", "pill", "cut"];
    public static IReadOnlyList<string> Densities { get; } = ["compact", "normal", "wide"];
    public static IReadOnlyList<string> UiSizes { get; } = ["small", "normal", "large"];

    public string SettingsPath { get; } = Path.Combine(VpsDeskDataPaths.RoamingRoot, "settings.json");

    public VpsDeskSettings Load()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return VpsDeskSettings.Default;
            var json = File.ReadAllText(SettingsPath);
            var loaded = JsonSerializer.Deserialize<VpsDeskSettings>(json, JsonOptions);
            return Sanitize(loaded ?? VpsDeskSettings.Default);
        }
        catch
        {
            return VpsDeskSettings.Default;
        }
    }

    public void Save(VpsDeskSettings settings)
    {
        var sanitized = Sanitize(settings);
        var directory = Path.GetDirectoryName(SettingsPath)!;
        Directory.CreateDirectory(directory);
        File.WriteAllText(SettingsPath, JsonSerializer.Serialize(sanitized, JsonOptions));
    }

    private static VpsDeskSettings Sanitize(VpsDeskSettings settings)
    {
        var language = settings.Language is "es-ES" or "en-US" or "system"
            ? settings.Language
            : "system";
        var refresh = RefreshPolicy.Intervals.Contains(settings.RefreshIntervalSeconds)
            ? settings.RefreshIntervalSeconds
            : 10;
        var metered = RefreshPolicy.MeteredIntervals.Contains(settings.MeteredRefreshSeconds)
            ? settings.MeteredRefreshSeconds
            : 30;
        var font = Math.Clamp(settings.TerminalFontSize, 11, 22);
        var scrollback = settings.TerminalScrollbackLines is 1000 or 2500 or 5000 or 10000 or 20000
            ? settings.TerminalScrollbackLines
            : 5000;
        var theme = ThemeCatalog.Theme(settings.Theme);

        return settings with
        {
            Language = language,
            RefreshIntervalSeconds = refresh,
            MeteredRefreshSeconds = metered,
            TerminalFontSize = font,
            TerminalScrollbackLines = scrollback,
            Theme = theme.Id,
            ThemeMode = theme.HasLight && settings.ThemeMode == "light" ? "light" : "dark",
            Accent = ThemeCatalog.Accents.Any(x => x.Id == settings.Accent) ? settings.Accent : "auto",
            ButtonStyle = ButtonStyles.Contains(settings.ButtonStyle) ? settings.ButtonStyle : "auto",
            ButtonShape = ButtonShapes.Contains(settings.ButtonShape) ? settings.ButtonShape : "auto",
            Density = Densities.Contains(settings.Density) ? settings.Density : "normal",
            UiSize = UiSizes.Contains(settings.UiSize) ? settings.UiSize : "normal",
            WindowOpacity = Math.Clamp(settings.WindowOpacity, 40, 100),
            PanelOpacity = Math.Clamp(settings.PanelOpacity, 40, 100),
            BackgroundOpacity = Math.Clamp(settings.BackgroundOpacity, 40, 100)
        };
    }
}

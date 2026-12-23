using Avalonia.Media;
using VpsDesk.Application.Runtime;
using VpsDesk.Desktop.Localization;
using VpsDesk.Desktop.Services;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Desktop.ViewModels;

/// <summary>Apariencia y frecuencia de actualización. Cada cambio se aplica y se guarda al momento.</summary>
public partial class SettingsViewModel
{
    private VpsDeskSettings _preferences = VpsDeskSettings.Default;

    public IReadOnlyList<OptionItem> ThemeOptions { get; } = ThemeCatalog.Themes
        .Select(theme => new OptionItem(theme.Id, () => theme.Name, () => T("Theme_" + theme.Id))
        {
            Background = Brush.Parse((theme.DefaultMode == "light" ? theme.Light! : theme.Dark).Canvas),
            Surface = Brush.Parse((theme.DefaultMode == "light" ? theme.Light! : theme.Dark).Card),
            Swatch = Brush.Parse(ThemeCatalog.Accent(theme.Accent, theme).Fill)
        })
        .ToArray();

    public IReadOnlyList<OptionItem> ModeOptions { get; } = Options("Appearance_Mode_", ["dark", "light"]);

    public IReadOnlyList<OptionItem> AccentOptions { get; } =
    [
        new OptionItem("auto", () => T("Appearance_Accent_auto")),
        .. ThemeCatalog.Accents.Select(accent => new OptionItem(accent.Id, () => T("Appearance_Accent_" + accent.Id))
        {
            Swatch = Brush.Parse(accent.Fill)
        })
    ];

    public IReadOnlyList<OptionItem> ButtonStyleOptions { get; } = Options("Appearance_Style_", AppSettingsStore.ButtonStyles);
    public IReadOnlyList<OptionItem> ShapeOptions { get; } = Options("Appearance_Shape_", AppSettingsStore.ButtonShapes);
    public IReadOnlyList<OptionItem> DensityOptions { get; } = Options("Appearance_Density_", AppSettingsStore.Densities);
    public IReadOnlyList<OptionItem> SizeOptions { get; } = Options("Appearance_Size_", AppSettingsStore.UiSizes);

    public IReadOnlyList<OptionItem> RefreshOptions { get; } = RefreshPolicy.Intervals
        .Select(seconds => new OptionItem(seconds.ToString(), () => seconds switch
        {
            0 => T("Refresh_Manual"),
            1 => T("Refresh_RealTime"),
            _ => Duration(seconds)
        }))
        .ToArray();

    public IReadOnlyList<OptionItem> MeteredOptions { get; } = RefreshPolicy.MeteredIntervals
        .Select(seconds => new OptionItem(seconds.ToString(), () => seconds switch
        {
            -1 => T("Refresh_Metered_Same"),
            0 => T("Refresh_Manual"),
            _ => string.Format(T("Refresh_Metered_AtLeast"), Duration(seconds))
        }))
        .ToArray();

    public bool ThemeHasLight => ThemeCatalog.Theme(_preferences.Theme).HasLight;
    public int RefreshIntervalSeconds => _preferences.RefreshIntervalSeconds;

    public string RefreshHint => _preferences.RefreshIntervalSeconds switch
    {
        0 => T("Refresh_Hint_Manual"),
        var s when RefreshPolicy.UsesStream(s) => T("Refresh_Hint_Live"),
        var s => string.Format(T("Refresh_Hint_Poll"), 3600 / s)
    };

    public OptionItem? SelectedTheme
    {
        get => Find(ThemeOptions, _preferences.Theme);
        set
        {
            if (value is null || value.Id == _preferences.Theme) return;
            // Un tema nuevo se ve como fue diseñado; después se puede volver a personalizar.
            Change(_preferences with
            {
                Theme = value.Id,
                ThemeMode = ThemeCatalog.Theme(value.Id).DefaultMode,
                Accent = "auto",
                ButtonStyle = "auto",
                ButtonShape = "auto"
            }, appearance: true);
        }
    }

    public OptionItem? SelectedMode
    {
        get => Find(ModeOptions, _preferences.ThemeMode);
        set { if (value is not null) Change(_preferences with { ThemeMode = value.Id }, appearance: true); }
    }

    public OptionItem? SelectedAccent
    {
        get => Find(AccentOptions, _preferences.Accent);
        set { if (value is not null) Change(_preferences with { Accent = value.Id }, appearance: true); }
    }

    public OptionItem? SelectedButtonStyle
    {
        get => Find(ButtonStyleOptions, _preferences.ButtonStyle);
        set { if (value is not null) Change(_preferences with { ButtonStyle = value.Id }, appearance: true); }
    }

    public OptionItem? SelectedShape
    {
        get => Find(ShapeOptions, _preferences.ButtonShape);
        set { if (value is not null) Change(_preferences with { ButtonShape = value.Id }, appearance: true); }
    }

    public OptionItem? SelectedDensity
    {
        get => Find(DensityOptions, _preferences.Density);
        set { if (value is not null) Change(_preferences with { Density = value.Id }, appearance: true); }
    }

    public OptionItem? SelectedSize
    {
        get => Find(SizeOptions, _preferences.UiSize);
        set { if (value is not null) Change(_preferences with { UiSize = value.Id }, appearance: true); }
    }

    public OptionItem? SelectedRefresh
    {
        get => Find(RefreshOptions, _preferences.RefreshIntervalSeconds.ToString());
        set { if (value is not null) Change(_preferences with { RefreshIntervalSeconds = int.Parse(value.Id) }); }
    }

    public OptionItem? SelectedMetered
    {
        get => Find(MeteredOptions, _preferences.MeteredRefreshSeconds.ToString());
        set { if (value is not null) Change(_preferences with { MeteredRefreshSeconds = int.Parse(value.Id) }); }
    }

    public bool PauseRefreshInBackground
    {
        get => _preferences.PauseRefreshInBackground;
        set => Change(_preferences with { PauseRefreshInBackground = value });
    }

    public int WindowOpacity
    {
        get => _preferences.WindowOpacity;
        set => Change(_preferences with { WindowOpacity = Math.Clamp(value, 40, 100) }, appearance: true);
    }

    public int PanelOpacity
    {
        get => _preferences.PanelOpacity;
        set => Change(_preferences with { PanelOpacity = Math.Clamp(value, 40, 100) }, appearance: true);
    }

    public int BackgroundDarkness
    {
        get => _preferences.BackgroundDarkness;
        set => Change(_preferences with { BackgroundDarkness = Math.Clamp(value, 0, 100) }, appearance: true);
    }

    public bool StartupAnimation
    {
        get => _preferences.StartupAnimation;
        set => Change(_preferences with { StartupAnimation = value });
    }

    private void Change(VpsDeskSettings next, bool appearance = false)
    {
        if (next == _preferences) return;
        _preferences = next;
        Persist();
        if (appearance) _applyAppearance(ToSettings());
        RefreshPreferenceBindings();
    }

    private void RefreshPreferenceBindings()
    {
        var theme = ThemeCatalog.Theme(_preferences.Theme);
        AccentOptions[0].Swatch = Brush.Parse(ThemeCatalog.Accent(theme.Accent, theme).Fill);
        foreach (var option in new[] { ThemeOptions, ModeOptions, AccentOptions, ButtonStyleOptions, ShapeOptions, DensityOptions, SizeOptions, RefreshOptions, MeteredOptions }
                     .SelectMany(x => x))
        {
            option.Refresh();
        }

        foreach (var name in new[]
                 {
                     nameof(SelectedTheme), nameof(SelectedMode), nameof(SelectedAccent), nameof(SelectedButtonStyle),
                     nameof(SelectedShape), nameof(SelectedDensity), nameof(SelectedSize), nameof(SelectedRefresh),
                     nameof(SelectedMetered), nameof(PauseRefreshInBackground), nameof(ThemeHasLight),
                     nameof(RefreshIntervalSeconds), nameof(RefreshHint), nameof(StartupAnimation),
                     nameof(WindowOpacity), nameof(PanelOpacity), nameof(BackgroundDarkness)
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private static string T(string key) => LocalizationService.T(key);

    private static string Duration(int seconds)
        => seconds < 60 ? $"{seconds} s" : $"{seconds / 60} min";

    private static IReadOnlyList<OptionItem> Options(string prefix, IReadOnlyList<string> ids)
        => ids.Select(id => new OptionItem(id, () => T(prefix + id))).ToArray();

    private static OptionItem? Find(IReadOnlyList<OptionItem> options, string id)
        => options.FirstOrDefault(x => x.Id == id);
}

namespace VpsDesk.Desktop.Themes;

/// <summary>Color de énfasis: relleno, texto sobre el relleno y variante legible sobre fondo oscuro o claro.</summary>
public sealed record AccentDefinition(string Id, string Fill, string OnFill, string OnDark, string OnLight);

/// <summary>Colores base de un tema en un modo (oscuro o claro). Los fondos suaves se calculan.</summary>
public sealed record ThemePalette(
    string Canvas, string Bar, string Card, string Inset, string Raised,
    string Line, string LineStrong, string CardBorder,
    string Text, string TextSecondary, string TextTertiary, string TextDisabled,
    string Terminal, string TerminalBar, string TerminalBorder, string TerminalAccent, string TerminalSecondary,
    string TerminalText, string TerminalMuted,
    string Success, string Warning, string Danger, string Info);

public sealed record ThemeDefinition(
    string Id,
    string Name,
    string Accent,
    string ButtonStyle,
    string ButtonShape,
    string DefaultMode,
    double RadiusS,
    double RadiusM,
    double RadiusL,
    string Font,
    ThemePalette Dark,
    ThemePalette? Light = null)
{
    public bool HasLight => Light is not null;
}

public static class ThemeCatalog
{
    private const string DefaultFont = "fonts:Inter#Inter, $Default";
    private const string UbuntuFont = "avares://VpsDesk.UI/Assets/Fonts/Ubuntu#Ubuntu, fonts:Inter#Inter, $Default";
    private const string CantarellFont = "avares://VpsDesk.UI/Assets/Fonts/Cantarell#Cantarell, fonts:Inter#Inter, $Default";
    private const string RajdhaniFont = "avares://VpsDesk.UI/Assets/Fonts/Rajdhani#Rajdhani, fonts:Inter#Inter, $Default";
    private const string MonoFont = "Cascadia Mono,Consolas,Roboto Mono,Droid Sans Mono,monospace";

    public static IReadOnlyList<AccentDefinition> Accents { get; } =
    [
        new("teal", "#0F766E", "#FFFFFF", "#5EEAD4", "#0F766E"),
        new("blue", "#1D63D8", "#FFFFFF", "#82B4FF", "#1A55B8"),
        new("fedora", "#3C6EB4", "#FFFFFF", "#79B8EE", "#2F5A96"),
        new("violet", "#6D3FD1", "#FFFFFF", "#C0A4FF", "#5B30B8"),
        new("pink", "#C02668", "#FFFFFF", "#FF8FBD", "#A81D59"),
        new("orange", "#C34113", "#FFFFFF", "#FF9A6C", "#A8360D"),
        new("green", "#4AF626", "#06210A", "#6DFF4D", "#1D6B12"),
        new("yellow", "#FCEE0A", "#141200", "#FCEE0A", "#6F6100")
    ];

    public static IReadOnlyList<ThemeDefinition> Themes { get; } =
    [
        new("dark", "Dark", "teal", "solid", "round", "dark", 6, 10, 16, DefaultFont,
            new("#0B0E13", "#0E1219", "#121826", "#0E131B", "#161E2C", "#1E2735", "#2A3444", "#1E2735",
                "#E8EDF5", "#9AA4B2", "#8290A3", "#56657A",
                "#080D19", "#101A2B", "#276276", "#69E5E8", "#DDB5FF", "#D7F3F0", "#A1B8C5",
                "#34D399", "#FBBF24", "#F87171", "#60A5FA")),

        new("linux", "Linux", "green", "outline", "sharp", "dark", 0, 0, 0, MonoFont,
            new("#050805", "#0A100A", "#0B120B", "#060A06", "#101A10", "#26462A", "#36623B", "#26462A",
                "#D3F5D3", "#9CCB9E", "#83AE86", "#4E6E50",
                "#000000", "#0A100A", "#26462A", "#6DFF4D", "#F5D76E", "#8CFF7A", "#83AE86",
                "#4ADE80", "#FBBF24", "#FF7B72", "#6CC7FF")),

        new("ubuntu", "Ubuntu", "orange", "solid", "round", "dark", 6, 8, 12, UbuntuFont,
            new("#241420", "#1C0F19", "#331F2D", "#26151F", "#3D2636", "#523648", "#6B4A60", "#523648",
                "#F7F2F5", "#D3C2CE", "#B7A2B1", "#7D6677",
                "#300A24", "#3D1430", "#6B3A58", "#FF9A6C", "#AD7FA8", "#EEEEEC", "#C6B3C0",
                "#5FD38D", "#FBBF24", "#FF8080", "#7FB8F0"),
            new("#F6F5F4", "#EBE9E7", "#FFFFFF", "#F1EFED", "#FFFFFF", "#D9D5D2", "#C4BEBA", "#D9D5D2",
                "#241F21", "#4F494C", "#625B5F", "#9B9498",
                "#300A24", "#3D1430", "#6B3A58", "#FF9A6C", "#AD7FA8", "#EEEEEC", "#C6B3C0",
                "#0E7A42", "#8A5300", "#B3261E", "#1A55B8")),

        new("fedora", "Fedora", "fedora", "soft", "round", "dark", 8, 12, 16, CantarellFont,
            new("#1E1E22", "#2A2A30", "#2F2F36", "#26262C", "#38383F", "#404049", "#55555F", "#404049",
                "#FFFFFF", "#C8C8D2", "#ABABB6", "#74747E",
                "#161A22", "#202634", "#37507A", "#79B8EE", "#C0A4FF", "#D0E4F7", "#9AB0C8",
                "#57E389", "#F8D45C", "#FF7B82", "#79B8EE"),
            new("#FAFAFB", "#EBEBED", "#FFFFFF", "#F2F2F4", "#FFFFFF", "#DCDCE0", "#C6C6CC", "#DCDCE0",
                "#222226", "#47474F", "#5C5C66", "#96969E",
                "#161A22", "#202634", "#37507A", "#79B8EE", "#C0A4FF", "#D0E4F7", "#9AB0C8",
                "#1B7A45", "#855800", "#C01C28", "#2F5A96")),

        new("mac", "Mac", "blue", "solid", "round", "light", 6, 8, 12, "SF Pro Text, Helvetica Neue, fonts:Inter#Inter, $Default",
            new("#1E1E1E", "#2B2B2D", "#2A2A2C", "#232325", "#353538", "#3D3D40", "#545458", "#3D3D40",
                "#F5F5F7", "#C7C7CC", "#AEAEB4", "#6E6E73",
                "#111113", "#1C1C1E", "#3D3D40", "#64D2FF", "#BF8CFF", "#E5E5EA", "#AEAEB4",
                "#32D74B", "#FFD60A", "#FF6961", "#64B5FF"),
            new("#F5F5F7", "#E8E8ED", "#FFFFFF", "#F2F2F7", "#FFFFFF", "#D8D8DE", "#C5C5CC", "#D8D8DE",
                "#1D1D1F", "#48484E", "#5C5C62", "#98989E",
                "#111113", "#1C1C1E", "#3D3D40", "#64D2FF", "#BF8CFF", "#E5E5EA", "#AEAEB4",
                "#1D7A34", "#855800", "#C4251B", "#0A58B8")),

        new("cyber", "Cyberpunk", "yellow", "neon", "cut", "dark", 0, 2, 2, RajdhaniFont,
            new("#0A0614", "#120A22", "#160D2A", "#0E0820", "#1F1238", "#3B2370", "#5A38A0", "#1C8FA8",
                "#EEF6FF", "#C2BDEB", "#A9A3D6", "#6A64A0",
                "#05030C", "#120A22", "#1C8FA8", "#00F0FF", "#FF2A6D", "#8FF8FF", "#A9A3D6",
                "#00F5A0", "#FCEE0A", "#FF3B7B", "#00F0FF"))
    ];

    /// <summary>
    /// Los 16 colores que usa la terminal remota (negro, rojo, verde, amarillo, azul, magenta, cian, blanco
    /// y sus versiones vivas). El fondo de la terminal es oscuro en todos los temas, también en modo claro.
    /// </summary>
    public static IReadOnlyList<string> Ansi(string? themeId) => themeId switch
    {
        // Verdes de fósforo, pero con los demás tonos distinguibles.
        "linux" => ["#4E6E50", "#FF7B72", "#6DFF4D", "#F5D76E", "#6CC7FF", "#D2A8FF", "#7EE8C8", "#D3F5D3",
                    "#83AE86", "#FFA198", "#A6FF8F", "#FFE899", "#A5D6FF", "#E2C5FF", "#B3F5E2", "#FFFFFF"],
        // Paleta clásica de la terminal de Ubuntu, algo aclarada para leerse sobre berenjena.
        "ubuntu" => ["#7A6672", "#FF5C57", "#8AE234", "#E9B96E", "#7FB8F0", "#C39BD3", "#34E2E2", "#EEEEEC",
                     "#A89AA3", "#FF8A80", "#B5F27A", "#FCE94F", "#A8D0FF", "#E3C1EE", "#8CF5F5", "#FFFFFF"],
        "fedora" => ["#5E6B82", "#FF7B82", "#57E389", "#F8D45C", "#79B8EE", "#C0A4FF", "#5FDDE5", "#D0E4F7",
                     "#8794AB", "#FFA3A8", "#8FF0AD", "#FFE48A", "#A6D0F7", "#D8C6FF", "#9AEEF3", "#FFFFFF"],
        "mac" => ["#6E6E73", "#FF6961", "#32D74B", "#FFD60A", "#64B5FF", "#BF8CFF", "#64D2FF", "#E5E5EA",
                  "#98989E", "#FF8F89", "#6EE67F", "#FFE45C", "#9CCFFF", "#D6B3FF", "#9BE3FF", "#FFFFFF"],
        "cyber" => ["#6A64A0", "#FF2A6D", "#00F5A0", "#FCEE0A", "#4D8DFF", "#D16BFF", "#00F0FF", "#EEF6FF",
                    "#A9A3D6", "#FF6B9A", "#6BFFC6", "#FFF86B", "#8BB4FF", "#E6A8FF", "#8FF8FF", "#FFFFFF"],
        _ => ["#5B6B80", "#F87171", "#34D399", "#FBBF24", "#60A5FA", "#C084FC", "#5EEAD4", "#D7F3F0",
              "#8290A3", "#FCA5A5", "#6EE7B7", "#FDE68A", "#93C5FD", "#DDB5FF", "#99F6E4", "#FFFFFF"]
    };

    public static ThemeDefinition Theme(string? id)
        => Themes.FirstOrDefault(x => x.Id == id) ?? Themes[0];

    public static AccentDefinition Accent(string? id, ThemeDefinition theme)
        => Accents.FirstOrDefault(x => x.Id == id) ?? Accents.First(x => x.Id == theme.Accent);
}

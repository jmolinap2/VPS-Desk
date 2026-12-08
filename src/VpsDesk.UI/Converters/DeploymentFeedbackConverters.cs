using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using VpsDesk.Application.Deployments;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Desktop.Converters;

public sealed class DeploymentStatusMessageConverter : IValueConverter
{
    private static IBrush InfoBackground => ThemeService.Brush("Info.Subtle");
    private static IBrush InfoBorder => ThemeService.Brush("Info.Border");
    private static IBrush InfoForeground => ThemeService.Brush("Info");
    private static IBrush SuccessBackground => ThemeService.Brush("Success.Subtle");
    private static IBrush SuccessBorder => ThemeService.Brush("Success.Border");
    private static IBrush SuccessForeground => ThemeService.Brush("Success");
    private static IBrush WarningBackground => ThemeService.Brush("Warning.Subtle");
    private static IBrush WarningBorder => ThemeService.Brush("Warning.Border");
    private static IBrush WarningForeground => ThemeService.Brush("Warning");
    private static IBrush ErrorBackground => ThemeService.Brush("Danger.Subtle");
    private static IBrush ErrorBorder => ThemeService.Brush("Danger.Border");
    private static IBrush ErrorForeground => ThemeService.Brush("Danger");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var message = value as string ?? string.Empty;
        var tone = Classify(message);
        var part = parameter as string ?? "foreground";

        return (tone, part) switch
        {
            (Tone.Success, "background") => SuccessBackground,
            (Tone.Success, "border") => SuccessBorder,
            (Tone.Success, "foreground") => SuccessForeground,
            (Tone.Success, "glyph") => "✓",
            (Tone.Warning, "background") => WarningBackground,
            (Tone.Warning, "border") => WarningBorder,
            (Tone.Warning, "foreground") => WarningForeground,
            (Tone.Warning, "glyph") => "!",
            (Tone.Error, "background") => ErrorBackground,
            (Tone.Error, "border") => ErrorBorder,
            (Tone.Error, "foreground") => ErrorForeground,
            (Tone.Error, "glyph") => "×",
            (_, "background") => InfoBackground,
            (_, "border") => InfoBorder,
            (_, "glyph") => "i",
            _ => InfoForeground
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();

    private static Tone Classify(string message)
    {
        if (ContainsAny(message,
                "fall", "fail", "bloque", "inválid", "invalid", "obligator", "no hay", "no se pudo",
                "detuvo", "problemas", "problems", "cancelad", "rechaz", "error"))
        {
            return Tone.Error;
        }

        if (ContainsAny(message, "advert", "warning", "warnings", "con advertencias", "con avisos", "configuración cambió"))
        {
            return Tone.Warning;
        }

        if (ContainsAny(message,
                "listo", "correcto", "pasó", "passed", "completad", "guardado", "healthy", "verificad",
                "detectado con receta", "modo genérico listo"))
        {
            return Tone.Success;
        }

        return Tone.Info;
    }

    private static bool ContainsAny(string value, params string[] terms)
        => terms.Any(term => value.Contains(term, StringComparison.OrdinalIgnoreCase));

    private enum Tone
    {
        Info,
        Success,
        Warning,
        Error
    }
}

public sealed class PreflightStatusConverter : IValueConverter
{
    private static IBrush PassedBackground => ThemeService.Brush("Success.Subtle");
    private static IBrush PassedBorder => ThemeService.Brush("Success.Border");
    private static IBrush PassedForeground => ThemeService.Brush("Success");
    private static IBrush WarningBackground => ThemeService.Brush("Warning.Subtle");
    private static IBrush WarningBorder => ThemeService.Brush("Warning.Border");
    private static IBrush WarningForeground => ThemeService.Brush("Warning");
    private static IBrush FailedBackground => ThemeService.Brush("Danger.Subtle");
    private static IBrush FailedBorder => ThemeService.Brush("Danger.Border");
    private static IBrush FailedForeground => ThemeService.Brush("Danger");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value is PreflightCheckStatus typed ? typed : PreflightCheckStatus.Warning;
        var part = parameter as string ?? "foreground";

        return (status, part) switch
        {
            (PreflightCheckStatus.Passed, "background") => PassedBackground,
            (PreflightCheckStatus.Passed, "border") => PassedBorder,
            (PreflightCheckStatus.Passed, "glyph") => "✓",
            (PreflightCheckStatus.Passed, "label") => "OK",
            (PreflightCheckStatus.Passed, _) => PassedForeground,
            (PreflightCheckStatus.Failed, "background") => FailedBackground,
            (PreflightCheckStatus.Failed, "border") => FailedBorder,
            (PreflightCheckStatus.Failed, "glyph") => "×",
            (PreflightCheckStatus.Failed, "label") => "FALLO",
            (PreflightCheckStatus.Failed, _) => FailedForeground,
            (_, "background") => WarningBackground,
            (_, "border") => WarningBorder,
            (_, "glyph") => "!",
            (_, "label") => "AVISO",
            _ => WarningForeground
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class PostflightStatusConverter : IValueConverter
{
    private static IBrush PassedBackground => ThemeService.Brush("Success.Subtle");
    private static IBrush PassedBorder => ThemeService.Brush("Success.Border");
    private static IBrush PassedForeground => ThemeService.Brush("Success");
    private static IBrush WarningBackground => ThemeService.Brush("Warning.Subtle");
    private static IBrush WarningBorder => ThemeService.Brush("Warning.Border");
    private static IBrush WarningForeground => ThemeService.Brush("Warning");
    private static IBrush FailedBackground => ThemeService.Brush("Danger.Subtle");
    private static IBrush FailedBorder => ThemeService.Brush("Danger.Border");
    private static IBrush FailedForeground => ThemeService.Brush("Danger");

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value is PostDeployCheckStatus typed ? typed : PostDeployCheckStatus.Warning;
        var part = parameter as string ?? "foreground";

        return (status, part) switch
        {
            (PostDeployCheckStatus.Passed, "background") => PassedBackground,
            (PostDeployCheckStatus.Passed, "border") => PassedBorder,
            (PostDeployCheckStatus.Passed, "glyph") => "✓",
            (PostDeployCheckStatus.Passed, "label") => "OK",
            (PostDeployCheckStatus.Passed, _) => PassedForeground,
            (PostDeployCheckStatus.Failed, "background") => FailedBackground,
            (PostDeployCheckStatus.Failed, "border") => FailedBorder,
            (PostDeployCheckStatus.Failed, "glyph") => "×",
            (PostDeployCheckStatus.Failed, "label") => "FALLO",
            (PostDeployCheckStatus.Failed, _) => FailedForeground,
            (_, "background") => WarningBackground,
            (_, "border") => WarningBorder,
            (_, "glyph") => "!",
            (_, "label") => "AVISO",
            _ => WarningForeground
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

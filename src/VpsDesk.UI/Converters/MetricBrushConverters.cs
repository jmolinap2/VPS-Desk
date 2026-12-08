using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using VpsDesk.Desktop.Themes;

namespace VpsDesk.Desktop.Converters;

/// <summary>
/// Semantic metric colors used by the dashboard.
/// CPU: warning from 60%, critical from 80%.
/// Memory and disk: warning from 70%, critical from 85%.
/// </summary>
public sealed class UsageToBrushConverter : IValueConverter
{
    private static IBrush Normal => ThemeService.Brush("Success");
    private static IBrush Warning => ThemeService.Brush("Warning");
    private static IBrush Critical => ThemeService.Brush("Danger");
    private static IBrush Neutral => ThemeService.Brush("Text.Tertiary");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (!TryGetUsage(value, out var usage)) return Neutral;

        var metric = parameter?.ToString()?.Trim().ToLowerInvariant();
        var (warningAt, criticalAt) = metric switch
        {
            "memory" => (70d, 85d),
            "disk" => (70d, 85d),
            _ => (60d, 80d)
        };

        if (usage >= criticalAt) return Critical;
        if (usage >= warningAt) return Warning;
        return Normal;
    }

    private static bool TryGetUsage(object? value, out double usage)
    {
        switch (value)
        {
            case double number:
                usage = Math.Clamp(number, 0, 100);
                return true;
            case float number:
                usage = Math.Clamp(number, 0, 100);
                return true;
            case decimal number:
                usage = Math.Clamp((double)number, 0, 100);
                return true;
            case int number:
                usage = Math.Clamp(number, 0, 100);
                return true;
            default:
                usage = 0;
                return false;
        }
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ConnectionToBrushConverter : IValueConverter
{
    private static IBrush Online => ThemeService.Brush("Success");
    private static IBrush Offline => ThemeService.Brush("Danger");
    private static IBrush Pending => ThemeService.Brush("Text.Tertiary");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value?.ToString() ?? string.Empty;
        if (status.Contains("online", StringComparison.OrdinalIgnoreCase)) return Online;
        if (status.Contains("offline", StringComparison.OrdinalIgnoreCase) ||
            status.Contains("failed", StringComparison.OrdinalIgnoreCase)) return Offline;
        return Pending;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class CapabilityToBrushConverter : IValueConverter
{
    private static IBrush Available => ThemeService.Brush("Success");
    private static IBrush Unavailable => ThemeService.Brush("Text.Tertiary");

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = value?.ToString() ?? string.Empty;
        return string.IsNullOrWhiteSpace(status)
               || status.Contains("unknown", StringComparison.OrdinalIgnoreCase)
               || status.Contains("unavailable", StringComparison.OrdinalIgnoreCase)
            ? Unavailable
            : Available;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

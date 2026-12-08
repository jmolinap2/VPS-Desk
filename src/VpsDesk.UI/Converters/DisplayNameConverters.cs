using System.Globalization;
using Avalonia.Data.Converters;
using VpsDesk.Desktop.Localization;
using VpsDesk.Domain.Servers;

namespace VpsDesk.Desktop.Converters;

/// <summary>
/// Texto en el idioma elegido para valores internos que se guardan o comparan en inglés (entorno, tipo de
/// acceso y estados). Solo cambia lo que se muestra; el valor sigue siendo el mismo.
/// </summary>
public sealed class DisplayNameConverter : IValueConverter
{
    public static DisplayNameConverter Instance { get; } = new();

    public static string Label(object? value)
    {
        var text = value?.ToString() ?? string.Empty;
        var key = text switch
        {
            nameof(ServerEnvironment.Production) => "Deployments_EnvProd",
            nameof(ServerEnvironment.Staging) => "Deployments_EnvStaging",
            nameof(ServerEnvironment.Development) => "Deployments_EnvDev",
            "PrivateKey" => "Auth_PrivateKey",
            "Password" => "Auth_Password",
            "Not checked" => "State_NotChecked",
            "Offline" or "SSH Offline" => "State_Offline",
            "SSH Online" => "State_Online",
            "Unknown" => "State_Unknown",
            "Unavailable" => "State_Unavailable",
            "Available" => "State_Available",
            _ => null
        };
        return key is null ? text : LocalizationService.T(key);
    }

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Label(value);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

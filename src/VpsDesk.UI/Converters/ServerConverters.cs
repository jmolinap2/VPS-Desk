using System;
using System.Linq;
using Avalonia.Data.Converters;

namespace VpsDesk.Desktop.Converters;

public static class ServerConverters
{
    /// <summary>True cuando el Id de la fila coincide con el del servidor en uso.</summary>
    public static readonly IMultiValueConverter IsActiveServer = new FuncMultiValueConverter<object?, bool>(values =>
    {
        var ids = values.ToArray();
        return ids is [Guid row, Guid active] && row == active;
    });
}

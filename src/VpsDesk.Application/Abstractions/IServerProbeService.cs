using VpsDesk.Domain.Servers;
using VpsDesk.Domain.Telemetry;

namespace VpsDesk.Application.Abstractions;

public interface IServerProbeService
{
    Task<CompatibilitySnapshot> CheckCompatibilityAsync(
        ServerProfile server,
        string? secret,
        CancellationToken cancellationToken = default);

    Task<ServerMetrics> ReadMetricsAsync(
        ServerProfile server,
        string? secret,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Tiempo real: una sola conexión por la que el servidor envía una muestra cada <paramref name="interval"/>.
    /// Termina sola pasados unos minutos (hay que volver a llamarla) y lanza si la conexión falla.
    /// <paramref name="onSample"/> se invoca desde un hilo de fondo.
    /// </summary>
    Task StreamMetricsAsync(
        ServerProfile server,
        string? secret,
        TimeSpan interval,
        Action<ServerMetrics> onSample,
        CancellationToken cancellationToken);
}

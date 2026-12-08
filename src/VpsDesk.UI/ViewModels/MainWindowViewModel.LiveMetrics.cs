using Avalonia.Threading;
using VpsDesk.Desktop.Localization;
using VpsDesk.Desktop.Services;
using VpsDesk.Domain.Servers;
using VpsDesk.Domain.Telemetry;

namespace VpsDesk.Desktop.ViewModels;

/// <summary>
/// Panel en tiempo real. El controlador del shell llama a <see cref="EnsureMetricsStream"/> mientras
/// el Panel está a la vista y a <see cref="StopMetricsStream"/> cuando deja de estarlo.
/// Todo se ejecuta en el hilo de la interfaz.
/// </summary>
public partial class MainWindowViewModel
{
    // Sin ninguna muestra en este tiempo la conexión se da por muerta (una red móvil puede
    // perderse sin avisar). La primera espera incluye conectar y reintentar.
    private static readonly TimeSpan FirstSampleTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan SampleTimeout = TimeSpan.FromSeconds(12);

    private CancellationTokenSource? _metricsStream;
    private ServerProfile? _metricsStreamServer;
    private int _metricsStreamSeconds;
    private bool _metricsStreamHasSample;
    private DateTimeOffset _metricsStreamActivityAt;
    private DateTimeOffset _metricsStreamRetryAt;

    public void EnsureMetricsStream(int seconds)
    {
        if (_server is null) return;
        var now = DateTimeOffset.UtcNow;

        if (_metricsStream is not null)
        {
            var limit = _metricsStreamHasSample ? SampleTimeout + TimeSpan.FromSeconds(seconds) : FirstSampleTimeout;
            var stalled = now - _metricsStreamActivityAt > limit;
            if (!stalled && ReferenceEquals(_metricsStreamServer, _server) && _metricsStreamSeconds == seconds) return;

            StopMetricsStream();
            if (stalled)
            {
                ReportStreamFailure("El servidor dejó de enviar datos.");
                return;
            }
        }

        if (now < _metricsStreamRetryAt) return;

        var cancellation = new CancellationTokenSource();
        _metricsStream = cancellation;
        _metricsStreamServer = _server;
        _metricsStreamSeconds = seconds;
        _metricsStreamHasSample = false;
        _metricsStreamActivityAt = now;
        _ = RunMetricsStreamAsync(_server, _activeSecret, seconds, cancellation);
    }

    public void StopMetricsStream()
    {
        var stream = _metricsStream;
        _metricsStream = null;
        stream?.Cancel();
    }

    private async Task RunMetricsStreamAsync(ServerProfile server, string? secret, int seconds, CancellationTokenSource cancellation)
    {
        try
        {
            await _probe.StreamMetricsAsync(
                server,
                secret,
                TimeSpan.FromSeconds(seconds),
                sample => Dispatcher.UIThread.Post(() => ApplyStreamSample(cancellation, server, sample)),
                cancellation.Token);
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            if (ReferenceEquals(_metricsStream, cancellation)) ReportStreamFailure(UserFacingErrors.Describe(ex));
        }
        finally
        {
            // Si terminó sola (renovación periódica), el siguiente tick abre otra.
            if (ReferenceEquals(_metricsStream, cancellation)) _metricsStream = null;
            cancellation.Dispose();
        }
    }

    private void ApplyStreamSample(CancellationTokenSource source, ServerProfile server, ServerMetrics sample)
    {
        if (!ReferenceEquals(_metricsStream, source) || !ReferenceEquals(_server, server)) return;

        _metricsStreamHasSample = true;
        _metricsStreamActivityAt = DateTimeOffset.UtcNow;
        _consecutiveProbeFailures = 0;
        if (ConnectionStatus != "SSH Online")
        {
            ConnectionStatus = "SSH Online";
            StatusMessage = _cachedCompatibility is { Distribution.Length: > 0 } known
                ? $"{known.Distribution} · {known.Kernel}"
                : "Telemetry updated.";
        }

        ApplyMetrics(sample);
        LastChecked = $"{LocalizationService.T("Refresh_Live")} · {DateTimeOffset.Now:HH:mm:ss}";
    }

    private void ReportStreamFailure(string detail)
    {
        HandleProbeFailure(periodic: true, detail, detail, "No se pudo actualizar el servidor");
        var wait = _consecutiveProbeFailures switch { <= 1 => 2, 2 => 5, 3 => 10, _ => 30 };
        _metricsStreamRetryAt = DateTimeOffset.UtcNow.AddSeconds(wait);
    }
}

namespace VpsDesk.Application.Runtime;

/// <summary>Cada cuánto se leen las métricas. 0 = solo manual; 1 = tiempo real.</summary>
public static class RefreshPolicy
{
    /// <summary>Hasta este intervalo se usa una sola conexión abierta en vez de reconectar en cada lectura.</summary>
    public const int StreamingMaxSeconds = 3;

    public static IReadOnlyList<int> Intervals { get; } = [1, 2, 3, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 0];

    /// <summary>Mínimos con red medida. -1 = igual que con wifi; 0 = solo manual.</summary>
    public static IReadOnlyList<int> MeteredIntervals { get; } = [30, 60, 300, 900, 0, -1];

    public static int EffectiveSeconds(int interval, int meteredMinimum, bool isMetered)
    {
        if (interval <= 0) return 0;
        if (!isMetered || meteredMinimum < 0) return interval;
        return meteredMinimum == 0 ? 0 : Math.Max(interval, meteredMinimum);
    }

    public static bool UsesStream(int seconds) => seconds is > 0 and <= StreamingMaxSeconds;
}

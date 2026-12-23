using System;
using System.Globalization;
using System.Text;
using VpsDesk.Domain.Telemetry;
using VpsDesk.Desktop.Localization;

namespace VpsDesk.Desktop.ViewModels;

public partial class MainWindowViewModel
{
    private ServerMetrics? _latestResourceMetrics;

    public string? BuildResourceReport()
    {
        var m = _latestResourceMetrics;
        if (m is null || m.ServerId != ActiveServerId) return null;
        var c = CultureInfo.InvariantCulture;
        return new StringBuilder()
            .AppendLine($"VPS Desk · {SelectedServerName}")
            .AppendLine($"{LocalizationService.T("ResourceReport_Connection")}: {ConnectionStatus}")
            .AppendLine($"{LocalizationService.T("ResourceReport_SampleTime")}: {m.Timestamp.ToLocalTime():yyyy-MM-dd HH:mm:ss zzz}")
            .AppendLine($"CPU: {m.CpuUsagePercent.ToString("F1", c)} %")
            .AppendLine($"{LocalizationService.T("ResourceReport_Load")} 1/5/15 min: {m.Load1.ToString("F2", c)} / {m.Load5.ToString("F2", c)} / {m.Load15.ToString("F2", c)}")
            .AppendLine($"RAM: {FormatBytes(m.MemoryUsedBytes)} / {FormatBytes(m.MemoryTotalBytes)} ({m.MemoryUsagePercent.ToString("F1", c)} %)")
            .AppendLine($"Swap: {FormatBytes(m.SwapUsedBytes)} / {FormatBytes(m.SwapTotalBytes)}")
            .AppendLine($"{LocalizationService.T("ResourceReport_RootDisk")}: {FormatBytes(m.DiskUsedBytes)} / {FormatBytes(m.DiskTotalBytes)} ({m.DiskUsagePercent.ToString("F1", c)} %)")
            .AppendLine($"{LocalizationService.T("ResourceReport_Network")}: RX {FormatRate(m.NetworkRxBytesPerSecond)} · TX {FormatRate(m.NetworkTxBytesPerSecond)}")
            .AppendLine($"{LocalizationService.T("Dashboard_Uptime")}: {FormatUptime(m.Uptime)}")
            .ToString();
    }
}

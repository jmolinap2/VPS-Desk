using System.Globalization;
using VpsDesk.Application.Abstractions;
using VpsDesk.Domain.Servers;
using VpsDesk.Domain.Telemetry;

namespace VpsDesk.Infrastructure.Monitoring;

public sealed class LinuxServerProbeService(ISshCommandExecutor ssh) : IServerProbeService
{
    public async Task<CompatibilitySnapshot> CheckCompatibilityAsync(
        ServerProfile server,
        string? secret,
        CancellationToken cancellationToken = default)
    {
        // Todo va dentro de un unico bash -lc "..." entre comillas dobles: las comillas
        // simples internas (awk, etc.) NO crean un contexto de quoting anidado en bash,
        // asi que cualquier $ sin escapar se expande de una vez (y a vacio) antes de que
        // el bash interno vea el script. Por eso cada $ que debe sobrevivir hasta la
        // ejecucion real lleva \$ (o \" para comillas literales).
        const string command = """
            bash -lc "echo DISTRO=\$(source /etc/os-release 2>/dev/null; printf '%s' \"\${PRETTY_NAME:-unknown}\"); echo KERNEL=\$(uname -sr 2>/dev/null); for c in bash systemctl journalctl docker git nginx; do command -v \$c >/dev/null 2>&1 && echo CAP_\$c=1 || echo CAP_\$c=0; done; docker compose version >/dev/null 2>&1 && echo CAP_compose=1 || echo CAP_compose=0; docker --version 2>/dev/null | sed 's/^/VER_docker=/'; docker compose version 2>/dev/null | sed 's/^/VER_compose=/'; git --version 2>/dev/null | sed 's/^/VER_git=/'; nginx -v 2>&1 | sed 's/^/VER_nginx=/'; systemctl --version 2>/dev/null | head -1 | sed 's/^/VER_systemd=/'"
            """;

        SshCommandResult result;
        try
        {
            result = await ssh.ExecuteAsync(new SshCommandRequest(server, command, TimeSpan.FromSeconds(12)), secret, cancellationToken);
        }
        catch (Exception ex)
        {
            return Failed(server.Id, ex.Message);
        }

        if (!result.Succeeded)
        {
            var detail = string.IsNullOrWhiteSpace(result.StandardError) ? "SSH probe failed." : result.StandardError.Trim();
            return Failed(server.Id, detail);
        }

        var values = ParseKeyValues(result.StandardOutput);
        var capabilities = new List<CapabilityResult>
        {
            new(ServerCapability.Ssh, true, Detail: $"{server.Username}@{server.Host}:{server.Port}"),
            new(ServerCapability.Linux, true, Detail: Get(values, "DISTRO")),
            Capability(ServerCapability.Bash, values, "bash"),
            new(ServerCapability.Sftp, true, Detail: "SSH transport connected; SFTP subsystem will be verified on first file operation."),
            Capability(ServerCapability.Systemd, values, "systemctl", Get(values, "VER_systemd")),
            Capability(ServerCapability.Journalctl, values, "journalctl"),
            Capability(ServerCapability.Docker, values, "docker", Get(values, "VER_docker")),
            Capability(ServerCapability.DockerCompose, values, "compose", Get(values, "VER_compose")),
            Capability(ServerCapability.Git, values, "git", Get(values, "VER_git")),
            Capability(ServerCapability.Nginx, values, "nginx", Get(values, "VER_nginx"))
        };

        var essential = capabilities.Where(x => x.Capability is ServerCapability.Ssh or ServerCapability.Linux or ServerCapability.Bash).ToList();
        var level = essential.All(x => x.Available)
            ? IsCertifiedHostinger(server, values)
                ? CompatibilityLevel.Certified
                : CompatibilityLevel.Compatible
            : essential.Any(x => x.Available)
                ? CompatibilityLevel.Partial
                : CompatibilityLevel.Unsupported;

        return new CompatibilitySnapshot(
            server.Id,
            level,
            Get(values, "DISTRO"),
            Get(values, "KERNEL"),
            capabilities,
            DateTimeOffset.UtcNow);
    }

    public async Task<ServerMetrics> ReadMetricsAsync(
        ServerProfile server,
        string? secret,
        CancellationToken cancellationToken = default)
    {
        // Ver comentario en CheckCompatibilityAsync: todo $ que debe llegar intacto al
        // bash -lc interno (aritmetica, $(...), variables de awk como $1/$2) necesita \$
        // aqui, porque va anidado dentro de un unico nivel de comillas dobles.
        const string command = """
            bash -lc "LC_ALL=C; read cpu u n s i w irq sirq st g gn < /proc/stat; total1=\$((u+n+s+i+w+irq+sirq+st)); idle1=\$((i+w)); rx1=\$(awk 'NR>2 {sub(/:/,\" \"); sum+=\$2} END {printf \"%.0f\", sum}' /proc/net/dev); tx1=\$(awk 'NR>2 {sub(/:/,\" \"); sum+=\$10} END {printf \"%.0f\", sum}' /proc/net/dev); sleep 1; read cpu u n s i w irq sirq st g gn < /proc/stat; total2=\$((u+n+s+i+w+irq+sirq+st)); idle2=\$((i+w)); rx2=\$(awk 'NR>2 {sub(/:/,\" \"); sum+=\$2} END {printf \"%.0f\", sum}' /proc/net/dev); tx2=\$(awk 'NR>2 {sub(/:/,\" \"); sum+=\$10} END {printf \"%.0f\", sum}' /proc/net/dev); dt=\$((total2-total1)); didle=\$((idle2-idle1)); if [ \$dt -gt 0 ]; then cpu_pct=\$(awk -v dt=\$dt -v di=\$didle 'BEGIN {printf \"%.2f\", (dt-di)*100/dt}'); else cpu_pct=0; fi; echo CPU=\$cpu_pct; awk '{print \"LOAD1=\"\$1; print \"LOAD5=\"\$2; print \"LOAD15=\"\$3}' /proc/loadavg; awk '/MemTotal:/ {mt=\$2*1024} /MemAvailable:/ {ma=\$2*1024} /SwapTotal:/ {st=\$2*1024} /SwapFree:/ {sf=\$2*1024} END {print \"MEM_TOTAL=\"mt; print \"MEM_USED=\"mt-ma; print \"SWAP_TOTAL=\"st; print \"SWAP_USED=\"st-sf}' /proc/meminfo; df -B1 --output=size,used / 2>/dev/null | tail -1 | awk '{print \"DISK_TOTAL=\"\$1; print \"DISK_USED=\"\$2}'; echo RX_BPS=\$((rx2-rx1)); echo TX_BPS=\$((tx2-tx1)); awk '{print \"UPTIME_SEC=\"int(\$1)}' /proc/uptime"
            """;

        var result = await ssh.ExecuteAsync(new SshCommandRequest(server, command, TimeSpan.FromSeconds(15)), secret, cancellationToken);
        if (!result.Succeeded)
        {
            var detail = string.IsNullOrWhiteSpace(result.StandardError) ? "Unable to read server metrics." : result.StandardError.Trim();
            throw new InvalidOperationException(detail);
        }

        var values = ParseKeyValues(result.StandardOutput);
        return new ServerMetrics(
            server.Id,
            Double(values, "CPU"),
            Double(values, "LOAD1"),
            Double(values, "LOAD5"),
            Double(values, "LOAD15"),
            Long(values, "MEM_USED"),
            Long(values, "MEM_TOTAL"),
            Long(values, "SWAP_USED"),
            Long(values, "SWAP_TOTAL"),
            Long(values, "DISK_USED"),
            Long(values, "DISK_TOTAL"),
            Double(values, "RX_BPS"),
            Double(values, "TX_BPS"),
            TimeSpan.FromSeconds(Double(values, "UPTIME_SEC")),
            DateTimeOffset.UtcNow);
    }

    // La conexión se renueva cada tantos minutos: si el teléfono desaparece sin cerrar, el bucle
    // remoto no se queda vivo para siempre.
    private static readonly TimeSpan StreamLifetime = TimeSpan.FromMinutes(10);

    // Heredoc entre comillas: nada se expande antes de llegar a bash. Una línea por muestra:
    // M|cpu|load1|load5|load15|memTotal|memUsed|swapTotal|swapUsed|diskTotal|diskUsed|rx/s|tx/s|uptime
    // Si la conexión se cierra, escribir falla y el bucle termina.
    private const string StreamScript = """
        exec bash <<'VPSDESK_STREAM'
        export LC_ALL=C
        cpu() { read -r _ u n s i w q sq st _ < /proc/stat; total=$((u+n+s+i+w+q+sq+st)); idle=$((i+w)); }
        net() { read -r rx tx < <(awk 'NR>2 {sub(/:/," "); r+=$2; t+=$10} END {printf "%.0f %.0f", r, t}' /proc/net/dev); }
        cpu; net
        for ((k=0; k<__SAMPLES__; k++)); do
          total1=$total; idle1=$idle; rx1=$rx; tx1=$tx
          sleep __SECONDS__
          cpu; net
          dt=$((total-total1)); busy=$((dt-(idle-idle1))); pct=0
          if ((dt>0)); then pct=$((busy*10000/dt)); fi
          read -r l1 l5 l15 _ < /proc/loadavg
          mem=$(awk '/^MemTotal:/ {mt=$2} /^MemAvailable:/ {ma=$2} /^SwapTotal:/ {s=$2} /^SwapFree:/ {f=$2} END {printf "%.0f|%.0f|%.0f|%.0f", mt*1024, (mt-ma)*1024, s*1024, (s-f)*1024}' /proc/meminfo)
          if ((k % 10 == 0)); then read -r dsize dused < <(df -B1 --output=size,used / 2>/dev/null | tail -1); fi
          read -r up _ < /proc/uptime
          printf 'M|%d.%02d|%s|%s|%s|%s|%s|%s|%s|%s|%s\n' $((pct/100)) $((pct%100)) "$l1" "$l5" "$l15" "$mem" "${dsize:-0}" "${dused:-0}" $(((rx-rx1)/__SECONDS__)) $(((tx-tx1)/__SECONDS__)) "${up%.*}" || exit 0
        done
        VPSDESK_STREAM
        """;

    public async Task StreamMetricsAsync(
        ServerProfile server,
        string? secret,
        TimeSpan interval,
        Action<ServerMetrics> onSample,
        CancellationToken cancellationToken)
    {
        var seconds = Math.Clamp((int)interval.TotalSeconds, 1, 60);
        var samples = Math.Max(1, (int)StreamLifetime.TotalSeconds / seconds);
        var command = StreamScript
            .Replace("__SECONDS__", seconds.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("__SAMPLES__", samples.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

        var result = await ssh.ExecuteAsync(
            new SshCommandRequest(server, command, StreamLifetime + TimeSpan.FromMinutes(2), line =>
            {
                if (TryParseSample(server.Id, line, out var sample)) onSample(sample!);
            }, IsContinuousStream: true),
            secret,
            cancellationToken);

        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Succeeded)
        {
            var detail = string.IsNullOrWhiteSpace(result.StandardError) ? "Unable to read server metrics." : result.StandardError.Trim();
            throw new InvalidOperationException(detail);
        }
    }

    private static bool TryParseSample(Guid serverId, string line, out ServerMetrics? sample)
    {
        sample = null;
        var parts = line.Split('|');
        if (parts.Length != 14 || parts[0] != "M") return false;

        var values = new double[parts.Length];
        for (var i = 1; i < parts.Length; i++)
        {
            if (!double.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out values[i])) return false;
        }

        sample = new ServerMetrics(
            serverId,
            values[1], values[2], values[3], values[4],
            MemoryUsedBytes: (long)values[6],
            MemoryTotalBytes: (long)values[5],
            SwapUsedBytes: (long)values[8],
            SwapTotalBytes: (long)values[7],
            DiskUsedBytes: (long)values[10],
            DiskTotalBytes: (long)values[9],
            values[11], values[12],
            TimeSpan.FromSeconds(values[13]),
            DateTimeOffset.UtcNow);
        return true;
    }

    private static CapabilityResult Capability(
        ServerCapability capability,
        IReadOnlyDictionary<string, string> values,
        string key,
        string? version = null)
        => new(capability,
            values.TryGetValue("CAP_" + key, out var available) && available == "1",
            version,
            null);

    private static CompatibilitySnapshot Failed(Guid serverId, string detail)
        => new(
            serverId,
            CompatibilityLevel.Unsupported,
            null,
            null,
            [new CapabilityResult(ServerCapability.Ssh, false, Detail: detail)],
            DateTimeOffset.UtcNow);

    private static bool IsCertifiedHostinger(ServerProfile server, IReadOnlyDictionary<string, string> values)
    {
        if (!string.Equals(server.ProviderLabel, "Hostinger", StringComparison.OrdinalIgnoreCase)) return false;
        return !string.IsNullOrWhiteSpace(Get(values, "DISTRO"));
    }

    private static Dictionary<string, string> ParseKeyValues(string content)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in content.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var index = line.IndexOf('=');
            if (index <= 0) continue;
            result[line[..index].Trim()] = line[(index + 1)..].Trim();
        }

        return result;
    }

    private static string? Get(IReadOnlyDictionary<string, string> values, string key)
        => values.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : null;

    private static double Double(IReadOnlyDictionary<string, string> values, string key)
        => values.TryGetValue(key, out var value) && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;

    private static long Long(IReadOnlyDictionary<string, string> values, string key)
        => values.TryGetValue(key, out var value) && long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)
            ? parsed
            : 0;
}

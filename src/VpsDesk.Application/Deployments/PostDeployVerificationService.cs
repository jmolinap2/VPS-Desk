using System.Text.RegularExpressions;
using VpsDesk.Application.Abstractions;
using VpsDesk.Domain.Servers;

namespace VpsDesk.Application.Deployments;

public enum PostDeployCheckStatus
{
    Passed,
    Warning,
    Failed
}

public sealed record PostDeployCheckResult(
    string Code,
    string Label,
    PostDeployCheckStatus Status,
    string? Detail = null,
    bool StateUnconfirmed = false);

public sealed record PostDeployVerificationRequest(
    ServerProfile Server,
    string RemoteRepositoryPath,
    string ComposeFile,
    IReadOnlyList<string> HttpHealthUrls,
    IReadOnlyList<string>? Services = null);

public sealed record PostDeployVerificationResult(
    IReadOnlyList<PostDeployCheckResult> Checks,
    DateTimeOffset CheckedAt)
{
    public bool Passed => Checks.All(x => x.Status != PostDeployCheckStatus.Failed);
    public bool HasWarnings => Checks.Any(x => x.Status == PostDeployCheckStatus.Warning);
    public bool IsStateConfirmed => Checks.Count > 0 && Checks.All(x => !x.StateUnconfirmed);
    public bool HasConfirmedFailure => Checks.Any(x => x.Status == PostDeployCheckStatus.Failed && !x.StateUnconfirmed);
    public bool IsHealthy => IsStateConfirmed && Passed && !HasWarnings;
}

public interface IPostDeployVerificationService
{
    Task<PostDeployVerificationResult> VerifyAsync(
        PostDeployVerificationRequest request,
        string? secret,
        CancellationToken cancellationToken = default);
}

public sealed class PostDeployVerificationService(ISshCommandExecutor ssh) : IPostDeployVerificationService
{
    private static readonly Regex SafeServiceName = new("^[A-Za-z0-9][A-Za-z0-9_.-]*$", RegexOptions.Compiled);

    private const string HealthcheckStartingText = "Docker healthcheck is still starting";
    private static readonly TimeSpan HealthcheckStartWait = TimeSpan.FromMinutes(4);
    private static readonly TimeSpan HealthcheckPollInterval = TimeSpan.FromSeconds(10);

    public async Task<PostDeployVerificationResult> VerifyAsync(
        PostDeployVerificationRequest request,
        string? secret,
        CancellationToken cancellationToken = default)
    {
        var checks = new List<PostDeployCheckResult>();

        // Tras recrear contenedores, un healthcheck pasa un rato en "starting" (p. ej. un Worker que aún no completa su
        // primer ciclo). Se espera a que resuelva en vez de informarlo como advertencia permanente.
        var waitStartedAt = DateTimeOffset.UtcNow;
        while (true)
        {
            var attempt = new List<PostDeployCheckResult>();
            await VerifyContainersAsync(request, secret, attempt, cancellationToken);
            var stillStarting = attempt.Any(c => c.Status == PostDeployCheckStatus.Warning
                && c.Detail?.Contains(HealthcheckStartingText, StringComparison.Ordinal) == true);
            if (!stillStarting || DateTimeOffset.UtcNow - waitStartedAt >= HealthcheckStartWait)
            {
                checks.AddRange(attempt);
                break;
            }

            await Task.Delay(HealthcheckPollInterval, cancellationToken);
        }

        foreach (var rawUrl in request.HttpHealthUrls)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) continue;
            await VerifyHttpAsync(request.Server, rawUrl.Trim(), secret, checks, cancellationToken);
        }

        return new PostDeployVerificationResult(checks, DateTimeOffset.UtcNow);
    }

    private async Task VerifyContainersAsync(
        PostDeployVerificationRequest request,
        string? secret,
        List<PostDeployCheckResult> checks,
        CancellationToken cancellationToken)
    {
        var repo = DeploymentPreflightService.ShellQuote(request.RemoteRepositoryPath.Trim().TrimEnd('/'));
        var compose = DeploymentPreflightService.ShellQuote(request.ComposeFile.Trim());
        var services = BuildServiceArguments(request.Services);

        var command =
            $"REPO={repo}; COMPOSE={compose}; " +
            "cd \"$REPO\" || exit 9; " +
            $"IDS=\"$(docker compose -f \"$COMPOSE\" ps -aq{services})\" || exit $?; " +
            "if [ -z \"$IDS\" ]; then echo __VPSDESK_NO_CONTAINERS__; exit 0; fi; " +
            "docker inspect --format '{{.Name}}|{{.State.Status}}|{{if .State.Health}}{{.State.Health.Status}}{{else}}none{{end}}|{{index .Config.Labels \"com.docker.compose.service\"}}' $IDS";

        var result = await SshReadRetry.ExecuteAsync(ssh,
            new SshCommandRequest(request.Server, command, TimeSpan.FromSeconds(20)),
            secret,
            cancellationToken);

        if (!result.Succeeded)
        {
            checks.Add(new PostDeployCheckResult(
                "compose-state",
                "Docker Compose container state",
                PostDeployCheckStatus.Failed,
                string.IsNullOrWhiteSpace(result.StandardError)
                    ? "Could not inspect the deployed containers."
                    : result.StandardError.Trim(),
                StateUnconfirmed: true));
            return;
        }

        var lines = result.StandardOutput
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (lines.Length == 0 || lines.Contains("__VPSDESK_NO_CONTAINERS__", StringComparer.Ordinal))
        {
            checks.Add(new PostDeployCheckResult(
                "compose-state",
                "Docker Compose containers",
                PostDeployCheckStatus.Failed,
                request.Services is { Count: > 0 }
                    ? "No running/stopped containers were found for the selected deployment target."
                    : "The selected Compose project has no containers after deployment."));
            return;
        }

        var observedServices = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (line == "__VPSDESK_NO_CONTAINERS__") continue;
            var parts = line.Split('|', 4, StringSplitOptions.TrimEntries);
            if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[1])) continue;

            var name = parts[0].Trim().TrimStart('/');
            var state = parts[1].Trim();
            var health = parts.Length >= 3 ? parts[2].Trim() : "none";

            if (parts.Length == 4) observedServices.Add(parts[3]);
            var status = state.Equals("running", StringComparison.OrdinalIgnoreCase)
                ? health.Equals("unhealthy", StringComparison.OrdinalIgnoreCase)
                    ? PostDeployCheckStatus.Failed
                    : health.Equals("starting", StringComparison.OrdinalIgnoreCase)
                        || (health.Equals("none", StringComparison.OrdinalIgnoreCase) && !request.HttpHealthUrls.Any(url => !string.IsNullOrWhiteSpace(url)))
                        ? PostDeployCheckStatus.Warning
                        : PostDeployCheckStatus.Passed
                : PostDeployCheckStatus.Failed;

            var detail = status switch
            {
                PostDeployCheckStatus.Passed => health.Equals("none", StringComparison.OrdinalIgnoreCase)
                    ? "Running · no Docker healthcheck configured."
                    : $"Running · health {health}.",
                PostDeployCheckStatus.Warning => health.Equals("none", StringComparison.OrdinalIgnoreCase)
                    ? "Running · no Docker healthcheck or HTTP check configured."
                    : $"Running · {HealthcheckStartingText}.",
                _ => $"State {state} · health {health}. Review the container logs."
            };

            checks.Add(new PostDeployCheckResult(
                $"container:{name}",
                $"Container {name}",
                status,
                detail));
        }
        foreach (var service in request.Services ?? [])
        {
            if (!string.IsNullOrWhiteSpace(service) && !observedServices.Contains(service.Trim()))
                checks.Add(new($"service:{service}", $"Compose service {service}", PostDeployCheckStatus.Failed,
                    "No container was found for this service."));
        }
        if (checks.Count == 0)
            checks.Add(new PostDeployCheckResult("compose-state", "Docker Compose container state",
                PostDeployCheckStatus.Failed, "Could not interpret the container state.", StateUnconfirmed: true));
    }

    private static string BuildServiceArguments(IReadOnlyList<string>? services)
    {
        if (services is null || services.Count == 0) return string.Empty;

        var values = services
            .Where(service => !string.IsNullOrWhiteSpace(service))
            .Select(service => service.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (var service in values)
        {
            if (!SafeServiceName.IsMatch(service))
            {
                throw new InvalidOperationException($"Invalid Docker Compose service name: '{service}'.");
            }
        }

        return values.Length == 0
            ? string.Empty
            : " " + string.Join(" ", values.Select(DeploymentPreflightService.ShellQuote));
    }

    private async Task VerifyHttpAsync(
        ServerProfile server,
        string rawUrl,
        string? secret,
        List<PostDeployCheckResult> checks,
        CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(rawUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            checks.Add(new PostDeployCheckResult(
                $"http:{rawUrl}",
                $"HTTP {rawUrl}",
                PostDeployCheckStatus.Failed,
                "Only absolute http:// or https:// health URLs are supported.", StateUnconfirmed: true));
            return;
        }

        var url = DeploymentPreflightService.ShellQuote(uri.AbsoluteUri);
        var command =
            $"URL={url}; " +
            "curl -sS -L -o /dev/null --connect-timeout 5 --max-time 15 -w '%{http_code}' \"$URL\"";

        var result = await SshReadRetry.ExecuteAsync(ssh,
            new SshCommandRequest(server, command, TimeSpan.FromSeconds(20)),
            secret,
            cancellationToken);

        var codeText = result.StandardOutput.Trim();
        var codeOk = int.TryParse(codeText, out var code) && code is >= 200 and <= 299;
        var status = result.Succeeded && codeOk
            ? PostDeployCheckStatus.Passed
            : PostDeployCheckStatus.Failed;

        var detail = status == PostDeployCheckStatus.Passed
            ? $"HTTP {code}."
            : !string.IsNullOrWhiteSpace(result.StandardError)
                ? result.StandardError.Trim()
                : string.IsNullOrWhiteSpace(codeText)
                    ? "No HTTP response was received."
                    : $"HTTP {codeText}.";

        checks.Add(new PostDeployCheckResult(
            $"http:{uri.AbsoluteUri}",
            $"HTTP {uri.AbsoluteUri}",
            status,
            detail,
            StateUnconfirmed: result.ExitCode == -1 || result.TimedOut || result.Cancelled));
    }
}

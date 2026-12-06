using Azure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using PoTraffic.Api.Infrastructure.Scheduling;
using PoTraffic.Api.Infrastructure.Storage;

namespace PoTraffic.Api.Infrastructure;

/// <summary>
/// Degraded when the context fell back to memory-only mode; Unhealthy when the durable
/// store is configured but not actually reachable right now. The old check only read the
/// startup <c>IsDurable</c> flag, so a post-startup Table Storage outage (every write
/// failing) still reported Healthy — masking the outage from App Service probes.
///
/// 401/403 are surfaced with copy operators can act on (RBAC role + identity hint) so
/// App Service uptime probes and dashboards show the real root cause, not a generic
/// "probe failed".
/// </summary>
public sealed class StorageHealthCheck(
    TableStorageContext db,
    IConfiguration configuration,
    ILogger<StorageHealthCheck> log) : IHealthCheck
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);

    /// <summary>
    /// <see cref="HealthCheckResult.Data"/> key for operator detail that must never reach an
    /// anonymous caller; <c>GET /api/diag</c> shows it to administrators in place of the description.
    /// </summary>
    public const string AdminDetailKey = "adminDetail";

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        if (!db.IsDurable)
            return HealthCheckResult.Degraded("MEMORY-ONLY mode — sign in with `az login` and verify Azure Table Storage access to persist data");

        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(ProbeTimeout);
            await db.ProbeStoreAsync(cts.Token);
            return HealthCheckResult.Healthy("Table Storage reachable");
        }
        catch (RequestFailedException rfe) when (rfe.Status is 401 or 403)
        {
            string accountName = configuration["AzureTable:AccountName"] ?? "<unknown>";
            string credentialSource = !string.IsNullOrWhiteSpace(configuration["AZURE_CLIENT_ID"])
                ? "user-assigned (AZURE_CLIENT_ID)"
                : "system-assigned (App Service MI)";

            string description =
                $"Storage authz denied ({rfe.ErrorCode ?? "AuthorizationPermissionMismatch"}) " +
                $"for account '{accountName}' via {credentialSource}. " +
                $"Grant 'Storage Table Data Contributor' on /subscriptions/.../storageAccounts/{accountName} " +
                $"to the {credentialSource} managed identity. RBAC propagation can take 3–5 minutes.";

            log.LogWarning("StorageHealthCheck: {Description}", description);
            // The description is served anonymously (/health/json), so it stays generic; the
            // account-specific fix-it text goes to the log and, via Data, to administrators
            // on /api/diag only.
            return HealthCheckResult.Unhealthy(
                $"Storage access denied ({rfe.Status}) — the app identity lacks a Table Storage data role; see logs",
                data: new Dictionary<string, object> { [AdminDetailKey] = description });
        }
        catch (Exception ex)
        {
            // Exception TYPE only: this description is served anonymously (/health/json), and
            // an exception message can carry the account URI. The full exception is logged.
            log.LogWarning(ex, "StorageHealthCheck: Table Storage probe failed");
            return HealthCheckResult.Unhealthy($"Table Storage probe failed: {ex.GetType().Name}");
        }
    }
}

/// <summary>
/// Surfaces background-scheduler liveness: a tick is expected every <see cref="BackgroundSchedulerService.TickInterval"/>, so a
/// stale or failed tick means polling and pruning have silently stopped.
/// </summary>
public sealed class SchedulerHealthCheck(IServiceProvider services) : IHealthCheck
{
    private static readonly TimeSpan StaleAfter = BackgroundSchedulerService.TickInterval * 2;

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        // Not registered at all (Testing host) or explicitly no-op → nothing to monitor.
        if (services.GetService<IJobScheduler>() is null or NoOpJobScheduler)
            return Task.FromResult(HealthCheckResult.Healthy("Scheduler disabled (Testing)"));

        SchedulerTickStatus tick = BackgroundSchedulerService.LastTick;
        if (tick.LastTickUtc is null)
            return Task.FromResult(HealthCheckResult.Degraded("Scheduler has not completed a tick yet"));
        if (DateTimeOffset.UtcNow - tick.LastTickUtc > StaleAfter)
            return Task.FromResult(HealthCheckResult.Unhealthy(
                $"Scheduler stalled — last tick {tick.LastTickUtc:O}"));
        if (!tick.Succeeded)
            return Task.FromResult(HealthCheckResult.Degraded($"Last scheduler tick failed: {tick.Error}"));
        return Task.FromResult(HealthCheckResult.Healthy($"Last tick {tick.LastTickUtc:O}"));
    }
}

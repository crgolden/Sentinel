namespace Sentinel.Listeners.Caretaker;

using Microsoft.Extensions.Diagnostics.HealthChecks;

public sealed class WorkerHealthCheck(WorkerPulse pulse) : IHealthCheck
{
    internal const string Name = "worker";

    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default) =>
        Task.FromResult(pulse.IsSilent ? HealthCheckResult.Unhealthy() : HealthCheckResult.Healthy());
}

namespace WindowsWebServiceManager.Services;

using System.Threading;
using System.Threading.Tasks;

public interface IHealthCheckService
{
    Task<HealthCheckResult> CheckAsync(string url, string? authorizationHeader, CancellationToken ct);
}

public sealed record HealthCheckResult(bool Ok, int? StatusCode, string? Error);

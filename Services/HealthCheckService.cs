namespace WindowsWebServiceManager.Services;

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WindowsWebServiceManager.Common;

public sealed class HealthCheckService : IHealthCheckService
{
    private readonly IHttpClientFactory _factory;
    private readonly ILogger<HealthCheckService> _logger;
    private readonly WebServiceManagerOptions _options;

    public HealthCheckService(
        IHttpClientFactory factory,
        ILogger<HealthCheckService> logger,
        IOptions<WebServiceManagerOptions> options)
    {
        _factory = factory;
        _logger = logger;
        _options = options.Value;
    }

    public async Task<HealthCheckResult> CheckAsync(string url, string? authorizationHeader, CancellationToken ct)
    {
        try
        {
            using var client = _factory.CreateClient("health");
            client.Timeout = _options.HealthCheck.Timeout;

            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            var auth = authorizationHeader ?? _options.ServiceAccount.HttpAuthorizationHeader;
            if (!string.IsNullOrWhiteSpace(auth))
                req.Headers.TryAddWithoutValidation("Authorization", auth);

            using var resp = await client.SendAsync(req, ct);
            return new HealthCheckResult(resp.IsSuccessStatusCode, (int)resp.StatusCode, null);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Health check failed for {Url}", url);
            return new HealthCheckResult(false, null, ex.Message);
        }
    }
}

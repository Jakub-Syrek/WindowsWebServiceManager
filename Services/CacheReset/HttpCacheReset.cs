namespace WindowsWebServiceManager.Services.CacheReset;

using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class HttpCacheReset : ICacheResetStrategy
{
    private readonly IHttpClientFactory _factory;
    private readonly ILogger<HttpCacheReset> _logger;
    private readonly WebServiceManagerOptions _options;

    public HttpCacheReset(
        IHttpClientFactory factory,
        ILogger<HttpCacheReset> logger,
        IOptions<WebServiceManagerOptions> options)
    {
        _factory = factory;
        _logger = logger;
        _options = options.Value;
    }

    public CacheResetMethod Method => CacheResetMethod.HttpEndpoint;

    public bool IsApplicable(WebAppDescriptor app) =>
        !string.IsNullOrWhiteSpace(app.Cache?.HttpEndpoint?.Url);

    public async Task<Result> ExecuteAsync(WebAppDescriptor app, CancellationToken ct)
    {
        var ep = app.Cache?.HttpEndpoint;
        if (ep == null || string.IsNullOrWhiteSpace(ep.Url))
            return Result.Fail("HttpEndpoint not configured");

        try
        {
            using var client = _factory.CreateClient("cache");
            client.Timeout = _options.HealthCheck.Timeout;

            var method = string.IsNullOrWhiteSpace(ep.Method) ? HttpMethod.Post : new HttpMethod(ep.Method);
            using var req = new HttpRequestMessage(method, ep.Url);

            var auth = ep.AuthorizationHeader
                       ?? app.HttpAuthorizationHeader
                       ?? _options.ServiceAccount.HttpAuthorizationHeader;
            if (!string.IsNullOrWhiteSpace(auth))
                req.Headers.TryAddWithoutValidation("Authorization", auth);

            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode)
                return Result.Fail(
                    new HttpRequestException($"HTTP {(int)resp.StatusCode}"),
                    $"Cache endpoint returned HTTP {(int)resp.StatusCode}");

            return Result.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "HTTP cache reset failed for {AppId}", app.Id);
            return Result.Fail(ex, $"HTTP cache reset failed: {ex.Message}");
        }
    }
}

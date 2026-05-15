namespace WindowsWebServiceManager.Tests;

using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services.CacheReset;
using WindowsWebServiceManager.Tests.Helpers;
using Xunit;

public class HttpCacheResetTests
{
    [Fact]
    public void IsApplicable_requires_endpoint_url()
    {
        var s = MakeStrategy(new StubHttpMessageHandler(HttpStatusCode.OK));
        Assert.False(s.IsApplicable(new WebAppDescriptor { Id = "a" }));
        Assert.True(s.IsApplicable(new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { HttpEndpoint = new HttpCacheEndpoint { Url = "http://x/y" } }
        }));
    }

    [Fact]
    public async Task Sends_configured_method_to_configured_url_and_succeeds_on_2xx()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.NoContent);
        var s = MakeStrategy(handler);

        var app = new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig
            {
                HttpEndpoint = new HttpCacheEndpoint { Url = "http://x/admin/cache", Method = "POST" }
            }
        };

        var r = await s.ExecuteAsync(app, CancellationToken.None);

        Assert.True(r.IsSuccess);
        Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Post, handler.Requests[0].Method);
        Assert.Equal("http://x/admin/cache", handler.Requests[0].RequestUri?.ToString());
    }

    [Fact]
    public async Task Returns_failure_on_non_2xx()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.InternalServerError);
        var s = MakeStrategy(handler);

        var app = new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { HttpEndpoint = new HttpCacheEndpoint { Url = "http://x/admin/cache" } }
        };

        var r = await s.ExecuteAsync(app, CancellationToken.None);

        Assert.True(r.IsFailure);
        var f = Assert.IsType<Result.Failure>(r);
        Assert.Contains("500", f.Message);
    }

    [Fact]
    public async Task Returns_failure_when_endpoint_not_configured()
    {
        var s = MakeStrategy(new StubHttpMessageHandler(HttpStatusCode.OK));
        var r = await s.ExecuteAsync(new WebAppDescriptor { Id = "a" }, CancellationToken.None);
        Assert.True(r.IsFailure);
    }

    [Fact]
    public async Task Uses_endpoint_auth_then_app_auth_then_service_account_auth()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK);
        var opts = new WebServiceManagerOptions
        {
            ServiceAccount = new ServiceAccountOptions { HttpAuthorizationHeader = "Bearer service" }
        };
        var s = new HttpCacheReset(
            StubHttpMessageHandler.AsFactory(handler),
            TestLogger.For<HttpCacheReset>(),
            Options.Create(opts));

        // Endpoint wins.
        await s.ExecuteAsync(new WebAppDescriptor
        {
            Id = "a",
            HttpAuthorizationHeader = "Bearer app",
            Cache = new CacheConfig
            {
                HttpEndpoint = new HttpCacheEndpoint
                {
                    Url = "http://x/e",
                    AuthorizationHeader = "Bearer endpoint"
                }
            }
        }, CancellationToken.None);
        Assert.Equal("Bearer endpoint", handler.Requests[^1].Headers.Authorization?.ToString());

        // App fallback when endpoint auth empty.
        await s.ExecuteAsync(new WebAppDescriptor
        {
            Id = "b",
            HttpAuthorizationHeader = "Bearer app",
            Cache = new CacheConfig { HttpEndpoint = new HttpCacheEndpoint { Url = "http://x/e" } }
        }, CancellationToken.None);
        Assert.Equal("Bearer app", handler.Requests[^1].Headers.Authorization?.ToString());

        // Service-account fallback when nothing else set.
        await s.ExecuteAsync(new WebAppDescriptor
        {
            Id = "c",
            Cache = new CacheConfig { HttpEndpoint = new HttpCacheEndpoint { Url = "http://x/e" } }
        }, CancellationToken.None);
        Assert.Equal("Bearer service", handler.Requests[^1].Headers.Authorization?.ToString());
    }

    private static HttpCacheReset MakeStrategy(StubHttpMessageHandler handler) =>
        new(
            StubHttpMessageHandler.AsFactory(handler),
            TestLogger.For<HttpCacheReset>(),
            Options.Create(new WebServiceManagerOptions()));
}

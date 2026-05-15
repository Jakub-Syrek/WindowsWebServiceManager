namespace WindowsWebServiceManager.Tests;

using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Services;
using WindowsWebServiceManager.Tests.Helpers;
using Xunit;

public class HealthCheckServiceTests
{
    [Fact]
    public async Task Maps_2xx_to_Ok()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, "ok");
        var svc = MakeService(handler);

        var r = await svc.CheckAsync("http://x/health", authorizationHeader: null, CancellationToken.None);

        Assert.True(r.Ok);
        Assert.Equal(200, r.StatusCode);
        Assert.Null(r.Error);
    }

    [Fact]
    public async Task Maps_5xx_to_not_Ok_with_status_code()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.ServiceUnavailable);
        var svc = MakeService(handler);

        var r = await svc.CheckAsync("http://x/health", null, CancellationToken.None);

        Assert.False(r.Ok);
        Assert.Equal(503, r.StatusCode);
    }

    [Fact]
    public async Task Exception_is_captured_as_error_message()
    {
        var handler = new StubHttpMessageHandler(_ => throw new HttpRequestException("boom"));
        var svc = MakeService(handler);

        var r = await svc.CheckAsync("http://x/health", null, CancellationToken.None);

        Assert.False(r.Ok);
        Assert.Null(r.StatusCode);
        Assert.Contains("boom", r.Error);
    }

    [Fact]
    public async Task Per_call_authorization_header_is_attached()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK);
        var svc = MakeService(handler);

        await svc.CheckAsync("http://x/health", "Bearer abc", CancellationToken.None);

        Assert.Equal("Bearer abc", handler.Requests[0].Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task Falls_back_to_service_account_authorization_header()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK);
        var opts = new WebServiceManagerOptions
        {
            ServiceAccount = new ServiceAccountOptions { HttpAuthorizationHeader = "Bearer sa-token" }
        };
        var svc = new HealthCheckService(
            StubHttpMessageHandler.AsFactory(handler),
            TestLogger.For<HealthCheckService>(),
            Options.Create(opts));

        await svc.CheckAsync("http://x/health", null, CancellationToken.None);

        Assert.Equal("Bearer sa-token", handler.Requests[0].Headers.Authorization?.ToString());
    }

    [Fact]
    public async Task Uses_GET_method()
    {
        var handler = new StubHttpMessageHandler(HttpStatusCode.OK);
        var svc = MakeService(handler);

        await svc.CheckAsync("http://x/health", null, CancellationToken.None);

        Assert.Equal(HttpMethod.Get, handler.Requests[0].Method);
    }

    private static HealthCheckService MakeService(StubHttpMessageHandler handler) =>
        new(
            StubHttpMessageHandler.AsFactory(handler),
            TestLogger.For<HealthCheckService>(),
            Options.Create(new WebServiceManagerOptions()));
}

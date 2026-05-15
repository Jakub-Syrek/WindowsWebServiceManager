namespace WindowsWebServiceManager.Tests;

using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services;
using WindowsWebServiceManager.Services.Managers;
using WindowsWebServiceManager.Tests.Helpers;
using Xunit;

/// <summary>
/// End-to-end test of <see cref="KestrelProcessManager"/> using the
/// <c>wwsm-testtarget.exe</c> tiny HTTP server that ships next to the test binaries.
/// Skips automatically if the test target is unavailable (e.g. solution-level
/// project reference isn't producing the output, or on a tooling-restricted box).
/// </summary>
public class KestrelProcessManagerE2ETests
{
    private static readonly string TargetExe = Path.Combine(AppContext.BaseDirectory, "wwsm-testtarget.exe");

    private static bool TargetAvailable() => File.Exists(TargetExe);

    [SkippableFact]
    public async Task Start_then_status_then_stop_round_trip()
    {
        Skip.IfNot(TargetAvailable(), $"Test target not at {TargetExe}");

        var port = FindFreePort();
        var app = new WebAppDescriptor
        {
            Id = "e2e",
            Name = "E2E Kestrel target",
            Type = WebAppType.Kestrel,
            HealthUrl = $"http://localhost:{port}/health",
            Process = new ProcessConfig
            {
                ExecutablePath = TargetExe,
                Arguments = $"--port {port}",
                WorkingDirectory = AppContext.BaseDirectory
            }
        };

        var mgr = BuildManager();

        try
        {
            var startResult = await mgr.StartAsync(app, CancellationToken.None);
            Assert.True(startResult.IsSuccess, $"Start failed: {((startResult as Result.Failure)?.Message)}");

            await WaitForReadyAsync(app.HealthUrl!, TimeSpan.FromSeconds(15));

            var stateResult = await mgr.GetStateAsync(app, CancellationToken.None);
            var s = Assert.IsType<Result<WebAppState>.Success>(stateResult);
            Assert.Equal(WebAppStatus.Running, s.Value.Status);
            Assert.True(s.Value.ProcessId > 0);
            Assert.True(s.Value.HealthHttpOk);
            Assert.Equal(200, s.Value.HealthHttpStatus);
        }
        finally
        {
            await mgr.StopAsync(app, CancellationToken.None);
        }

        var stopped = await mgr.GetStateAsync(app, CancellationToken.None);
        var ss = Assert.IsType<Result<WebAppState>.Success>(stopped);
        Assert.Equal(WebAppStatus.Stopped, ss.Value.Status);
    }

    [SkippableFact]
    public async Task Unhealthy_health_endpoint_is_reported_as_Unhealthy()
    {
        Skip.IfNot(TargetAvailable(), $"Test target not at {TargetExe}");

        var port = FindFreePort();
        var app = new WebAppDescriptor
        {
            Id = "e2e-unhealthy",
            Type = WebAppType.Kestrel,
            HealthUrl = $"http://localhost:{port}/health",
            Process = new ProcessConfig
            {
                ExecutablePath = TargetExe,
                Arguments = $"--port {port} --unhealthy",
                WorkingDirectory = AppContext.BaseDirectory
            }
        };

        var mgr = BuildManager();
        try
        {
            await mgr.StartAsync(app, CancellationToken.None);
            await WaitForSocketAsync(port, TimeSpan.FromSeconds(15));

            var stateResult = await mgr.GetStateAsync(app, CancellationToken.None);
            var s = Assert.IsType<Result<WebAppState>.Success>(stateResult);
            Assert.Equal(WebAppStatus.Unhealthy, s.Value.Status);
            Assert.False(s.Value.HealthHttpOk);
            Assert.Equal(503, s.Value.HealthHttpStatus);
        }
        finally
        {
            await mgr.StopAsync(app, CancellationToken.None);
        }
    }

    [SkippableFact]
    public async Task Starting_twice_returns_failure_on_the_second_attempt()
    {
        Skip.IfNot(TargetAvailable(), $"Test target not at {TargetExe}");

        var port = FindFreePort();
        var app = new WebAppDescriptor
        {
            Id = "e2e-twice",
            Type = WebAppType.Kestrel,
            Process = new ProcessConfig
            {
                ExecutablePath = TargetExe,
                Arguments = $"--port {port}",
                WorkingDirectory = AppContext.BaseDirectory
            }
        };

        var mgr = BuildManager();
        try
        {
            var first = await mgr.StartAsync(app, CancellationToken.None);
            Assert.True(first.IsSuccess);
            await WaitForSocketAsync(port, TimeSpan.FromSeconds(15));

            var second = await mgr.StartAsync(app, CancellationToken.None);
            Assert.True(second.IsFailure);
        }
        finally
        {
            await mgr.StopAsync(app, CancellationToken.None);
        }
    }

    private static KestrelProcessManager BuildManager()
    {
        var opts = Options.Create(new WebServiceManagerOptions());
        var health = new HealthCheckService(
            new SimpleHttpClientFactory(),
            TestLogger.For<HealthCheckService>(),
            opts);
        return new KestrelProcessManager(TestLogger.For<KestrelProcessManager>(), health);
    }

    private static int FindFreePort()
    {
        var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static async Task WaitForReadyAsync(string url, TimeSpan timeout)
    {
        using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(2) };
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                using var r = await http.GetAsync(url);
                if (r.IsSuccessStatusCode) return;
            }
            catch { /* not up yet */ }
            await Task.Delay(200);
        }
        throw new TimeoutException($"{url} never became ready within {timeout}");
    }

    private static async Task WaitForSocketAsync(int port, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            using var probe = new System.Net.Sockets.TcpClient();
            try
            {
                await probe.ConnectAsync(IPAddress.Loopback, port);
                return;
            }
            catch { /* not listening yet */ }
            await Task.Delay(200);
        }
        throw new TimeoutException($"localhost:{port} never accepted a connection within {timeout}");
    }

    private sealed class SimpleHttpClientFactory : System.Net.Http.IHttpClientFactory
    {
        public System.Net.Http.HttpClient CreateClient(string name) => new();
    }
}

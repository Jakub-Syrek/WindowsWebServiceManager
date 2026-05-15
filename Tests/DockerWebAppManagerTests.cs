namespace WindowsWebServiceManager.Tests;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services;
using WindowsWebServiceManager.Services.Managers;
using WindowsWebServiceManager.Tests.Helpers;
using Xunit;

public class DockerWebAppManagerTests
{
    [Theory]
    [InlineData("running", WebAppStatus.Running)]
    [InlineData("RUNNING", WebAppStatus.Running)]
    [InlineData("created", WebAppStatus.Stopped)]
    [InlineData("exited", WebAppStatus.Stopped)]
    [InlineData("paused", WebAppStatus.Stopped)]
    [InlineData("dead", WebAppStatus.Stopped)]
    [InlineData("restarting", WebAppStatus.Starting)]
    [InlineData("removing", WebAppStatus.Stopping)]
    [InlineData("garbage", WebAppStatus.Unknown)]
    public void MapStatus_translates_docker_state(string raw, WebAppStatus expected)
    {
        Assert.Equal(expected, DockerWebAppManager.MapStatus(raw));
    }

    [Fact]
    public void BuildEnvironment_returns_null_when_no_docker_host()
    {
        Assert.Null(DockerWebAppManager.BuildEnvironment(new WebAppDescriptor { Id = "a" }));
    }

    [Fact]
    public void BuildEnvironment_emits_DOCKER_HOST_when_configured()
    {
        var env = DockerWebAppManager.BuildEnvironment(new WebAppDescriptor
        {
            Id = "a",
            DockerHost = "tcp://example:2375"
        });
        Assert.NotNull(env);
        Assert.Equal("tcp://example:2375", env!["DOCKER_HOST"]);
    }

    [Fact]
    public async Task GetStateAsync_reports_NotFound_when_inspect_fails()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync("docker", Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>())
              .Returns(new ProcessRunResult(1, string.Empty, "No such container: x"));

        var mgr = MakeManager(runner);
        var r = await mgr.GetStateAsync(new WebAppDescriptor { Id = "x", Type = WebAppType.Docker, ContainerName = "x" }, CancellationToken.None);

        var s = Assert.IsType<Result<WebAppState>.Success>(r);
        Assert.Equal(WebAppStatus.NotFound, s.Value.Status);
    }

    [Fact]
    public async Task GetStateAsync_reports_Running_for_running_container_without_health_url()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync("docker", Arg.Is<string>(a => a.StartsWith("inspect")), Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>())
              .Returns(new ProcessRunResult(0, "running\n", string.Empty));

        var mgr = MakeManager(runner);
        var r = await mgr.GetStateAsync(new WebAppDescriptor { Id = "x", Type = WebAppType.Docker, ContainerName = "x" }, CancellationToken.None);

        var s = Assert.IsType<Result<WebAppState>.Success>(r);
        Assert.Equal(WebAppStatus.Running, s.Value.Status);
    }

    [Fact]
    public async Task GetStateAsync_marks_running_container_as_Unhealthy_when_health_probe_fails()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync("docker", Arg.Is<string>(a => a.StartsWith("inspect")), Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>())
              .Returns(new ProcessRunResult(0, "running", string.Empty));

        var health = Substitute.For<IHealthCheckService>();
        health.CheckAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
              .Returns(new HealthCheckResult(false, 503, null));

        var mgr = new DockerWebAppManager(TestLogger.For<DockerWebAppManager>(), health, runner);

        var r = await mgr.GetStateAsync(new WebAppDescriptor
        {
            Id = "x",
            Type = WebAppType.Docker,
            ContainerName = "x",
            HealthUrl = "http://localhost:8080/healthz"
        }, CancellationToken.None);

        var s = Assert.IsType<Result<WebAppState>.Success>(r);
        Assert.Equal(WebAppStatus.Unhealthy, s.Value.Status);
        Assert.False(s.Value.HealthHttpOk);
        Assert.Equal(503, s.Value.HealthHttpStatus);
    }

    [Fact]
    public async Task Start_invokes_docker_start_with_container_name()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync("docker", Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>())
              .Returns(new ProcessRunResult(0, string.Empty, string.Empty));

        var mgr = MakeManager(runner);
        var r = await mgr.StartAsync(new WebAppDescriptor { Id = "x", Type = WebAppType.Docker, ContainerName = "frontend" }, CancellationToken.None);

        Assert.True(r.IsSuccess);
        await runner.Received(1).RunAsync("docker", "start frontend", Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Stop_and_Restart_invoke_correct_docker_subcommands()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync("docker", Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>())
              .Returns(new ProcessRunResult(0, string.Empty, string.Empty));

        var mgr = MakeManager(runner);
        await mgr.StopAsync(new WebAppDescriptor { Id = "x", Type = WebAppType.Docker, ContainerName = "frontend" }, CancellationToken.None);
        await mgr.RestartAsync(new WebAppDescriptor { Id = "x", Type = WebAppType.Docker, ContainerName = "frontend" }, CancellationToken.None);

        await runner.Received().RunAsync("docker", "stop frontend", Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>());
        await runner.Received().RunAsync("docker", "restart frontend", Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Start_returns_failure_when_container_name_missing()
    {
        var runner = Substitute.For<IProcessRunner>();
        var mgr = MakeManager(runner);

        var r = await mgr.StartAsync(new WebAppDescriptor { Id = "x", Type = WebAppType.Docker }, CancellationToken.None);

        Assert.True(r.IsFailure);
        await runner.DidNotReceive().RunAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Operations_propagate_DOCKER_HOST_via_environment()
    {
        var runner = Substitute.For<IProcessRunner>();
        runner.RunAsync("docker", Arg.Any<string>(), Arg.Any<IReadOnlyDictionary<string, string?>?>(), Arg.Any<CancellationToken>())
              .Returns(new ProcessRunResult(0, "running", string.Empty));

        var mgr = MakeManager(runner);
        await mgr.GetStateAsync(new WebAppDescriptor
        {
            Id = "x",
            Type = WebAppType.Docker,
            ContainerName = "frontend",
            DockerHost = "tcp://remote:2375"
        }, CancellationToken.None);

        var calls = runner.ReceivedCalls().ToList();
        Assert.NotEmpty(calls);
        var env = (IReadOnlyDictionary<string, string?>?)calls[0].GetArguments()[2];
        Assert.NotNull(env);
        Assert.Equal("tcp://remote:2375", env!["DOCKER_HOST"]);
    }

    private static DockerWebAppManager MakeManager(IProcessRunner runner)
    {
        var health = Substitute.For<IHealthCheckService>();
        health.CheckAsync(Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
              .Returns(new HealthCheckResult(true, 200, null));
        return new DockerWebAppManager(TestLogger.For<DockerWebAppManager>(), health, runner);
    }
}

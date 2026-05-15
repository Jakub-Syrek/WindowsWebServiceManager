namespace WindowsWebServiceManager.Services.Managers;

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class DockerWebAppManager : IWebAppManager
{
    private readonly ILogger<DockerWebAppManager> _logger;
    private readonly IHealthCheckService _health;
    private readonly IProcessRunner _runner;

    public DockerWebAppManager(
        ILogger<DockerWebAppManager> logger,
        IHealthCheckService health,
        IProcessRunner runner)
    {
        _logger = logger;
        _health = health;
        _runner = runner;
    }

    public WebAppType SupportedType => WebAppType.Docker;

    public async Task<Result<WebAppState>> GetStateAsync(WebAppDescriptor app, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(app.ContainerName))
            return new Result<WebAppState>.Failure(
                new InvalidOperationException("ContainerName missing"), "ContainerName missing");

        var inspect = await _runner.RunAsync(
            "docker",
            $"inspect -f \"{{{{.State.Status}}}}\" {app.ContainerName}",
            BuildEnvironment(app),
            ct);

        if (inspect.ExitCode != 0)
            return new Result<WebAppState>.Success(
                new WebAppState(app, WebAppStatus.NotFound, null, null, null, null, inspect.Stderr.Trim()));

        var dockerStatus = inspect.Stdout.Trim();
        var status = MapStatus(dockerStatus);

        HealthCheckResult? hc = null;
        if (status == WebAppStatus.Running && !string.IsNullOrWhiteSpace(app.HealthUrl))
        {
            hc = await _health.CheckAsync(app.HealthUrl!, app.HttpAuthorizationHeader, ct);
            if (!hc.Ok) status = WebAppStatus.Unhealthy;
        }

        return new Result<WebAppState>.Success(
            new WebAppState(app, status, null, null, hc?.Ok, hc?.StatusCode, $"docker.State.Status={dockerStatus}"));
    }

    public Task<Result> StartAsync(WebAppDescriptor app, CancellationToken ct) =>
        ExecDockerVoid(app, $"start {app.ContainerName}", "start", ct);

    public Task<Result> StopAsync(WebAppDescriptor app, CancellationToken ct) =>
        ExecDockerVoid(app, $"stop {app.ContainerName}", "stop", ct);

    public Task<Result> RestartAsync(WebAppDescriptor app, CancellationToken ct) =>
        ExecDockerVoid(app, $"restart {app.ContainerName}", "restart", ct);

    private async Task<Result> ExecDockerVoid(WebAppDescriptor app, string args, string op, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(app.ContainerName))
            return Result.Fail("ContainerName missing");

        var r = await _runner.RunAsync("docker", args, BuildEnvironment(app), ct);
        if (r.ExitCode == 0) return Result.Ok();

        _logger.LogError("docker {Op} failed for {AppId}: {Err}", op, app.Id, r.Stderr);
        return Result.Fail(new InvalidOperationException(r.Stderr), $"docker {op} failed: {r.Stderr.Trim()}");
    }

    internal static IReadOnlyDictionary<string, string?>? BuildEnvironment(WebAppDescriptor app) =>
        string.IsNullOrWhiteSpace(app.DockerHost)
            ? null
            : new Dictionary<string, string?> { ["DOCKER_HOST"] = app.DockerHost };

    internal static WebAppStatus MapStatus(string s) => s.ToLowerInvariant() switch
    {
        "running" => WebAppStatus.Running,
        "created" => WebAppStatus.Stopped,
        "exited" => WebAppStatus.Stopped,
        "paused" => WebAppStatus.Stopped,
        "dead" => WebAppStatus.Stopped,
        "restarting" => WebAppStatus.Starting,
        "removing" => WebAppStatus.Stopping,
        _ => WebAppStatus.Unknown
    };
}

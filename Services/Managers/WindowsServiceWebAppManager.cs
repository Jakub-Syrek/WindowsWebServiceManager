namespace WindowsWebServiceManager.Services.Managers;

using System;
using System.ServiceProcess;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class WindowsServiceWebAppManager : IWebAppManager
{
    private readonly ILogger<WindowsServiceWebAppManager> _logger;
    private readonly IHealthCheckService _health;
    private readonly WebServiceManagerOptions _options;
    private readonly IWindowsImpersonator _impersonator;

    public WindowsServiceWebAppManager(
        ILogger<WindowsServiceWebAppManager> logger,
        IHealthCheckService health,
        IOptions<WebServiceManagerOptions> options,
        IWindowsImpersonator impersonator)
    {
        _logger = logger;
        _health = health;
        _options = options.Value;
        _impersonator = impersonator;
    }

    public WebAppType SupportedType => WebAppType.WindowsService;

    public async Task<Result<WebAppState>> GetStateAsync(WebAppDescriptor app, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(app.ServiceName))
            return new Result<WebAppState>.Failure(
                new InvalidOperationException("ServiceName missing"), "ServiceName missing");

        try
        {
            var (status, finalStatus, hc) = await ImpersonateAsync(app, async () =>
            {
                using var sc = CreateController(app);
                var s = MapStatus(sc.Status);
                HealthCheckResult? h = null;
                if (s == WebAppStatus.Running && !string.IsNullOrWhiteSpace(app.HealthUrl))
                    h = await _health.CheckAsync(app.HealthUrl!, app.HttpAuthorizationHeader, ct);
                var f = (s, h) switch
                {
                    (WebAppStatus.Running, { Ok: false }) => WebAppStatus.Unhealthy,
                    _ => s
                };
                return (s, f, h);
            });

            return new Result<WebAppState>.Success(
                new WebAppState(app, finalStatus, null, null, hc?.Ok, hc?.StatusCode,
                    BuildDetail(app, status)));
        }
        catch (InvalidOperationException ex) when (IsServiceMissing(ex))
        {
            return new Result<WebAppState>.Success(
                new WebAppState(app, WebAppStatus.NotFound, null, null, null, null, ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Service state lookup failed for {AppId}", app.Id);
            return new Result<WebAppState>.Failure(ex, ex.Message);
        }
    }

    public Task<Result> StartAsync(WebAppDescriptor app, CancellationToken ct) =>
        RunAsync(app, sc =>
        {
            if (sc.Status == ServiceControllerStatus.Running) return;
            if (sc.Status != ServiceControllerStatus.StartPending)
                sc.Start();
            sc.WaitForStatus(ServiceControllerStatus.Running, _options.Operation.StateTransitionTimeout);
        }, "start", ct);

    public Task<Result> StopAsync(WebAppDescriptor app, CancellationToken ct) =>
        RunAsync(app, sc =>
        {
            if (sc.Status == ServiceControllerStatus.Stopped) return;
            if (sc.CanStop && sc.Status != ServiceControllerStatus.StopPending)
                sc.Stop();
            sc.WaitForStatus(ServiceControllerStatus.Stopped, _options.Operation.StateTransitionTimeout);
        }, "stop", ct);

    public async Task<Result> RestartAsync(WebAppDescriptor app, CancellationToken ct)
    {
        var stop = await StopAsync(app, ct);
        if (stop is Result.Failure) return stop;
        return await StartAsync(app, ct);
    }

    internal static WebAppStatus MapStatus(ServiceControllerStatus s) => s switch
    {
        ServiceControllerStatus.Running => WebAppStatus.Running,
        ServiceControllerStatus.Stopped => WebAppStatus.Stopped,
        ServiceControllerStatus.StartPending => WebAppStatus.Starting,
        ServiceControllerStatus.StopPending => WebAppStatus.Stopping,
        ServiceControllerStatus.ContinuePending => WebAppStatus.Starting,
        ServiceControllerStatus.PausePending => WebAppStatus.Stopping,
        ServiceControllerStatus.Paused => WebAppStatus.Stopped,
        _ => WebAppStatus.Unknown
    };

    private Task<Result> RunAsync(WebAppDescriptor app, Action<ServiceController> action, string op, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(app.ServiceName))
            return Task.FromResult(Result.Fail("ServiceName missing"));

        return ImpersonateAsync(app, () => Task.Run<Result>(() =>
        {
            try
            {
                using var sc = CreateController(app);
                action(sc);
                return Result.Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Service {Op} failed for {AppId}", op, app.Id);
                return Result.Fail(ex, $"{op} failed: {ex.Message}");
            }
        }, ct));
    }

    private ServiceController CreateController(WebAppDescriptor app)
    {
        var remote = !string.IsNullOrWhiteSpace(app.MachineName) && app.MachineName != ".";
        return remote
            ? new ServiceController(app.ServiceName!, app.MachineName!)
            : new ServiceController(app.ServiceName!);
    }

    private Task<T> ImpersonateAsync<T>(WebAppDescriptor app, Func<Task<T>> body)
    {
        var remote = !string.IsNullOrWhiteSpace(app.MachineName) && app.MachineName != ".";
        if (remote && _options.ServiceAccount.HasWindowsCredentials)
            return _impersonator.RunAsync(_options.ServiceAccount.ToNetworkCredential(), body);
        return body();
    }

    private static string BuildDetail(WebAppDescriptor app, WebAppStatus status) =>
        string.IsNullOrWhiteSpace(app.MachineName)
            ? $"service={app.ServiceName}"
            : $"service={app.ServiceName} machine={app.MachineName}";

    private static bool IsServiceMissing(InvalidOperationException ex) =>
        ex.Message.Contains("was not found", StringComparison.OrdinalIgnoreCase) ||
        ex.Message.Contains("not found on computer", StringComparison.OrdinalIgnoreCase) ||
        ex.InnerException is System.ComponentModel.Win32Exception;
}

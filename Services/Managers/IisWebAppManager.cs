namespace WindowsWebServiceManager.Services.Managers;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Web.Administration;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class IisWebAppManager : IWebAppManager
{
    private readonly ILogger<IisWebAppManager> _logger;
    private readonly IHealthCheckService _health;
    private readonly IIisServerManagerFactory _serverManagerFactory;

    public IisWebAppManager(
        ILogger<IisWebAppManager> logger,
        IHealthCheckService health,
        IIisServerManagerFactory serverManagerFactory)
    {
        _logger = logger;
        _health = health;
        _serverManagerFactory = serverManagerFactory;
    }

    public WebAppType SupportedType => WebAppType.Iis;

    public Task<Result<WebAppState>> GetStateAsync(WebAppDescriptor app, CancellationToken ct) =>
        RunAsync(app, sm =>
        {
            var status = WebAppStatus.Unknown;
            string? detail = null;

            if (!string.IsNullOrWhiteSpace(app.IisSiteName))
            {
                var site = sm.Sites[app.IisSiteName!];
                if (site == null)
                    return new Result<WebAppState>.Success(
                        new WebAppState(app, WebAppStatus.NotFound, null, null, null, null,
                            $"IIS site '{app.IisSiteName}' not found"));

                status = MapState(site.State);
                detail = $"site={site.Name} state={site.State}";
            }
            else if (!string.IsNullOrWhiteSpace(app.IisAppPoolName))
            {
                var pool = sm.ApplicationPools[app.IisAppPoolName!];
                if (pool == null)
                    return new Result<WebAppState>.Success(
                        new WebAppState(app, WebAppStatus.NotFound, null, null, null, null,
                            $"IIS app pool '{app.IisAppPoolName}' not found"));

                status = MapState(pool.State);
                detail = $"pool={pool.Name} state={pool.State}";
            }
            else
            {
                return new Result<WebAppState>.Failure(
                    new InvalidOperationException("IIS descriptor requires IisSiteName or IisAppPoolName"),
                    "Missing IIS target");
            }

            return new Result<WebAppState>.Success(
                new WebAppState(app, status, null, null, null, null, detail));
        }, ct);

    public Task<Result> StartAsync(WebAppDescriptor app, CancellationToken ct) =>
        RunVoidAsync(app, sm =>
        {
            if (!string.IsNullOrWhiteSpace(app.IisSiteName))
                sm.Sites[app.IisSiteName!].Start();
            else if (!string.IsNullOrWhiteSpace(app.IisAppPoolName))
                sm.ApplicationPools[app.IisAppPoolName!].Start();
            else
                throw new InvalidOperationException("IIS descriptor requires IisSiteName or IisAppPoolName");
        }, "IIS start", ct);

    public Task<Result> StopAsync(WebAppDescriptor app, CancellationToken ct) =>
        RunVoidAsync(app, sm =>
        {
            if (!string.IsNullOrWhiteSpace(app.IisSiteName))
                sm.Sites[app.IisSiteName!].Stop();
            else if (!string.IsNullOrWhiteSpace(app.IisAppPoolName))
                sm.ApplicationPools[app.IisAppPoolName!].Stop();
            else
                throw new InvalidOperationException("IIS descriptor requires IisSiteName or IisAppPoolName");
        }, "IIS stop", ct);

    public async Task<Result> RestartAsync(WebAppDescriptor app, CancellationToken ct)
    {
        var stop = await StopAsync(app, ct);
        if (stop is Result.Failure) return stop;
        await Task.Delay(500, ct);
        return await StartAsync(app, ct);
    }

    public Result RecyclePool(WebAppDescriptor app)
    {
        if (string.IsNullOrWhiteSpace(app.IisAppPoolName))
            return Result.Fail("IIS pool recycle requires IisAppPoolName");

        try
        {
            using var sm = _serverManagerFactory.Create(app);
            var pool = sm.ApplicationPools[app.IisAppPoolName!]
                ?? throw new InvalidOperationException($"App pool '{app.IisAppPoolName}' not found");
            pool.Recycle();
            return Result.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "IIS pool recycle failed for {AppId}", app.Id);
            return Result.Fail(ex, $"Pool recycle failed: {ex.Message}");
        }
    }

    internal static WebAppStatus MapState(ObjectState s) => s switch
    {
        ObjectState.Started => WebAppStatus.Running,
        ObjectState.Starting => WebAppStatus.Starting,
        ObjectState.Stopped => WebAppStatus.Stopped,
        ObjectState.Stopping => WebAppStatus.Stopping,
        _ => WebAppStatus.Unknown
    };

    private Task<Result<WebAppState>> RunAsync(
        WebAppDescriptor app,
        Func<ServerManager, Result<WebAppState>> action,
        CancellationToken ct)
    {
        return Task.Run(() =>
        {
            try
            {
                using var sm = _serverManagerFactory.Create(app);
                return action(sm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "IIS state lookup failed for {AppId}", app.Id);
                return (Result<WebAppState>)new Result<WebAppState>.Failure(ex, ex.Message);
            }
        }, ct);
    }

    private Task<Result> RunVoidAsync(
        WebAppDescriptor app,
        Action<ServerManager> action,
        string op,
        CancellationToken ct)
    {
        return Task.Run<Result>(() =>
        {
            try
            {
                using var sm = _serverManagerFactory.Create(app);
                action(sm);
                return Result.Ok();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "{Op} failed for {AppId}", op, app.Id);
                return Result.Fail(ex, $"{op} failed: {ex.Message}");
            }
        }, ct);
    }
}

namespace WindowsWebServiceManager.Services.CacheReset;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services.Managers;

/// <summary>
/// Cache reset by recycling/restarting the host. For IIS app pools this performs a
/// graceful recycle that drops the in-process cache without dropping requests;
/// for everything else it is a full restart.
/// </summary>
public sealed class RecycleCacheReset : ICacheResetStrategy
{
    private readonly IWebAppManagerFactory _factory;
    private readonly ILogger<RecycleCacheReset> _logger;

    public RecycleCacheReset(IWebAppManagerFactory factory, ILogger<RecycleCacheReset> logger)
    {
        _factory = factory;
        _logger = logger;
    }

    public CacheResetMethod Method => CacheResetMethod.Recycle;

    public bool IsApplicable(WebAppDescriptor app) => true;

    public async Task<Result> ExecuteAsync(WebAppDescriptor app, CancellationToken ct)
    {
        if (app.Type == WebAppType.Iis && !string.IsNullOrWhiteSpace(app.IisAppPoolName))
        {
            var mgr = _factory.Resolve(WebAppType.Iis);
            if (mgr is IisWebAppManager iis)
                return iis.RecyclePool(app);
        }

        var fallback = _factory.Resolve(app.Type);
        return await fallback.RestartAsync(app, ct);
    }
}

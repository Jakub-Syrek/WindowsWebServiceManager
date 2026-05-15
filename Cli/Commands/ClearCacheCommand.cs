namespace WindowsWebServiceManager.Cli.Commands;

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services;
using WindowsWebServiceManager.Services.CacheReset;

public sealed class ClearCacheCommand : ICliCommand
{
    private readonly IWebAppRepository _repo;
    private readonly CacheResetCoordinator _coordinator;
    private readonly ConsoleRenderer _renderer;

    public ClearCacheCommand(IWebAppRepository repo, CacheResetCoordinator coordinator, ConsoleRenderer renderer)
    {
        _repo = repo;
        _coordinator = coordinator;
        _renderer = renderer;
    }

    public async Task<int> ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (args.Length == 0)
        {
            _renderer.Failure("Usage: wwsm clear-cache <id> [--method recycle|http|purge-files]");
            return 2;
        }

        var app = await _repo.FindAsync(args[0], ct);
        if (app == null) { _renderer.Failure($"Application '{args[0]}' not found"); return 1; }

        CacheResetMethod? method = null;
        for (int i = 1; i < args.Length - 1; i++)
        {
            if (args[i].Equals("--method", StringComparison.OrdinalIgnoreCase))
            {
                method = ParseMethod(args[i + 1]);
                if (method == null) { _renderer.Failure($"Unknown method '{args[i + 1]}'"); return 2; }
            }
        }

        var available = _coordinator.AvailableFor(app);
        if (available.Count == 0)
        {
            _renderer.Failure($"No cache reset method available for '{app.Id}'");
            return 1;
        }

        if (method == null)
        {
            method = _renderer.PromptCacheMethod(available);
            if (method == null) return 1;
        }
        else if (!available.Contains(method.Value))
        {
            _renderer.Failure($"Method '{method}' is not available for '{app.Id}'. Configure it in appsettings or choose another.");
            return 1;
        }

        _renderer.Info($"Clearing cache for {app.Id} via {method}...");
        var r = await _coordinator.ExecuteAsync(app, method.Value, ct);
        return r.Match(
            () => { _renderer.Success($"Cache cleared for {app.Id} ({method})"); return 0; },
            (_, m) => { _renderer.Failure(m); return 1; });
    }

    internal static CacheResetMethod? ParseMethod(string s) => s.ToLowerInvariant() switch
    {
        "recycle" => CacheResetMethod.Recycle,
        "http" or "httpendpoint" => CacheResetMethod.HttpEndpoint,
        "purge-files" or "purge" or "purgefiles" => CacheResetMethod.PurgeFiles,
        _ => null
    };
}

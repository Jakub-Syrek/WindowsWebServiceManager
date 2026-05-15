namespace WindowsWebServiceManager.Services.CacheReset;

using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

/// <summary>
/// Resolves and runs the user-chosen cache reset strategy for a given app.
/// </summary>
public sealed class CacheResetCoordinator
{
    private readonly IReadOnlyDictionary<CacheResetMethod, ICacheResetStrategy> _strategies;

    public CacheResetCoordinator(IEnumerable<ICacheResetStrategy> strategies)
    {
        _strategies = strategies.ToDictionary(s => s.Method);
    }

    public IReadOnlyList<CacheResetMethod> AvailableFor(WebAppDescriptor app) =>
        _strategies.Values
            .Where(s => s.IsApplicable(app))
            .Select(s => s.Method)
            .ToList();

    public Task<Result> ExecuteAsync(WebAppDescriptor app, CacheResetMethod method, CancellationToken ct)
    {
        if (!_strategies.TryGetValue(method, out var strategy))
            return Task.FromResult(Result.Fail($"No strategy registered for method '{method}'"));

        if (!strategy.IsApplicable(app))
            return Task.FromResult(Result.Fail($"Method '{method}' is not configured for app '{app.Id}'"));

        return strategy.ExecuteAsync(app, ct);
    }
}

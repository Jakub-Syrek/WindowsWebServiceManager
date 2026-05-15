namespace WindowsWebServiceManager.Services;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class WebAppRepository : IWebAppRepository
{
    private readonly WebServiceManagerOptions _options;
    private readonly IIisDiscoveryService _iisDiscovery;
    private readonly object _gate = new();
    private IReadOnlyList<WebAppDescriptor>? _cache;

    public WebAppRepository(IOptions<WebServiceManagerOptions> options, IIisDiscoveryService iisDiscovery)
    {
        _options = options.Value;
        _iisDiscovery = iisDiscovery;
    }

    public Task<IReadOnlyList<WebAppDescriptor>> GetAllAsync(CancellationToken ct)
    {
        lock (_gate)
        {
            if (_cache != null) return Task.FromResult(_cache);

            var merged = new List<WebAppDescriptor>(_options.Applications);

            if (_options.IisAutoDiscovery)
            {
                var discovered = _iisDiscovery.DiscoverApplications();
                var existingIds = new HashSet<string>(merged.Select(a => a.Id), StringComparer.OrdinalIgnoreCase);
                foreach (var d in discovered)
                {
                    if (!existingIds.Contains(d.Id))
                        merged.Add(d);
                }
            }

            _cache = merged;
            return Task.FromResult<IReadOnlyList<WebAppDescriptor>>(merged);
        }
    }

    public async Task<WebAppDescriptor?> FindAsync(string id, CancellationToken ct)
    {
        var all = await GetAllAsync(ct);
        return all.FirstOrDefault(a => string.Equals(a.Id, id, StringComparison.OrdinalIgnoreCase));
    }
}

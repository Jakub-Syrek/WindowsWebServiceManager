namespace WindowsWebServiceManager.Services;

using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;
using Microsoft.Web.Administration;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class IisDiscoveryService : IIisDiscoveryService
{
    private readonly ILogger<IisDiscoveryService> _logger;

    public IisDiscoveryService(ILogger<IisDiscoveryService> logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<WebAppDescriptor> DiscoverApplications()
    {
        var result = new List<WebAppDescriptor>();
        try
        {
            using var sm = new ServerManager();

            foreach (var pool in sm.ApplicationPools)
            {
                result.Add(new WebAppDescriptor
                {
                    Id = $"iis-pool:{pool.Name}",
                    Name = $"IIS Pool: {pool.Name}",
                    Type = WebAppType.Iis,
                    IisAppPoolName = pool.Name
                });
            }

            foreach (var site in sm.Sites)
            {
                var binding = site.Bindings.Count > 0 ? site.Bindings[0] : null;
                string? healthUrl = null;
                if (binding != null && (binding.Protocol == "http" || binding.Protocol == "https"))
                {
                    var info = binding.BindingInformation;
                    var parts = info?.Split(':');
                    var port = parts != null && parts.Length > 1 ? parts[1] : "80";
                    healthUrl = $"{binding.Protocol}://localhost:{port}/";
                }

                result.Add(new WebAppDescriptor
                {
                    Id = $"iis-site:{site.Name}",
                    Name = $"IIS Site: {site.Name}",
                    Type = WebAppType.Iis,
                    IisSiteName = site.Name,
                    HealthUrl = healthUrl
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "IIS auto-discovery skipped: {Message}", ex.Message);
        }
        return result;
    }
}

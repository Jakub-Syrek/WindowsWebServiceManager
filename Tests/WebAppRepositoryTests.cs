namespace WindowsWebServiceManager.Tests;

using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Options;
using NSubstitute;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services;
using Xunit;

public class WebAppRepositoryTests
{
    [Fact]
    public async Task Returns_static_descriptors_when_auto_discovery_disabled()
    {
        var opts = new WebServiceManagerOptions
        {
            IisAutoDiscovery = false,
            Applications =
            {
                new WebAppDescriptor { Id = "a", Name = "A", Type = WebAppType.Kestrel }
            }
        };
        var discovery = Substitute.For<IIisDiscoveryService>();
        var repo = new WebAppRepository(Options.Create(opts), discovery);

        var apps = await repo.GetAllAsync(CancellationToken.None);

        Assert.Single(apps);
        Assert.Equal("a", apps[0].Id);
        discovery.DidNotReceive().DiscoverApplications();
    }

    [Fact]
    public async Task Merges_static_descriptors_with_discovered_iis_apps()
    {
        var opts = new WebServiceManagerOptions
        {
            IisAutoDiscovery = true,
            Applications =
            {
                new WebAppDescriptor { Id = "static", Type = WebAppType.Kestrel }
            }
        };
        var discovery = Substitute.For<IIisDiscoveryService>();
        discovery.DiscoverApplications().Returns(new[]
        {
            new WebAppDescriptor { Id = "iis-pool:DefaultAppPool", Type = WebAppType.Iis }
        });
        var repo = new WebAppRepository(Options.Create(opts), discovery);

        var apps = await repo.GetAllAsync(CancellationToken.None);

        Assert.Equal(2, apps.Count);
        Assert.Contains(apps, a => a.Id == "static");
        Assert.Contains(apps, a => a.Id == "iis-pool:DefaultAppPool");
    }

    [Fact]
    public async Task Static_id_wins_over_colliding_discovered_id()
    {
        var staticDescriptor = new WebAppDescriptor { Id = "iis-pool:DefaultAppPool", Name = "Static wins", Type = WebAppType.Iis };
        var opts = new WebServiceManagerOptions
        {
            IisAutoDiscovery = true,
            Applications = { staticDescriptor }
        };
        var discovery = Substitute.For<IIisDiscoveryService>();
        discovery.DiscoverApplications().Returns(new[]
        {
            new WebAppDescriptor { Id = "iis-pool:DefaultAppPool", Name = "Auto", Type = WebAppType.Iis }
        });
        var repo = new WebAppRepository(Options.Create(opts), discovery);

        var apps = await repo.GetAllAsync(CancellationToken.None);

        Assert.Single(apps);
        Assert.Equal("Static wins", apps[0].Name);
    }

    [Fact]
    public async Task Find_is_case_insensitive()
    {
        var opts = new WebServiceManagerOptions
        {
            IisAutoDiscovery = false,
            Applications = { new WebAppDescriptor { Id = "Orders-API" } }
        };
        var repo = new WebAppRepository(Options.Create(opts), Substitute.For<IIisDiscoveryService>());

        var app = await repo.FindAsync("orders-api", CancellationToken.None);
        Assert.NotNull(app);
        Assert.Equal("Orders-API", app!.Id);
    }

    [Fact]
    public async Task Find_returns_null_for_unknown_id()
    {
        var opts = new WebServiceManagerOptions { IisAutoDiscovery = false };
        var repo = new WebAppRepository(Options.Create(opts), Substitute.For<IIisDiscoveryService>());

        Assert.Null(await repo.FindAsync("nope", CancellationToken.None));
    }

    [Fact]
    public async Task Discovery_runs_only_once_for_process_lifetime()
    {
        var opts = new WebServiceManagerOptions { IisAutoDiscovery = true };
        var discovery = Substitute.For<IIisDiscoveryService>();
        discovery.DiscoverApplications().Returns(System.Array.Empty<WebAppDescriptor>());
        var repo = new WebAppRepository(Options.Create(opts), discovery);

        await repo.GetAllAsync(CancellationToken.None);
        await repo.GetAllAsync(CancellationToken.None);
        await repo.GetAllAsync(CancellationToken.None);

        discovery.Received(1).DiscoverApplications();
    }
}

namespace WindowsWebServiceManager.Tests;

using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services;
using WindowsWebServiceManager.Services.CacheReset;
using WindowsWebServiceManager.Tests.Helpers;
using Xunit;

public class RecycleCacheResetTests
{
    [Fact]
    public void IsApplicable_is_always_true()
    {
        var s = new RecycleCacheReset(Substitute.For<IWebAppManagerFactory>(), TestLogger.For<RecycleCacheReset>());
        Assert.True(s.IsApplicable(new WebAppDescriptor { Id = "a", Type = WebAppType.Kestrel }));
        Assert.True(s.IsApplicable(new WebAppDescriptor { Id = "b", Type = WebAppType.Docker }));
    }

    [Fact]
    public async Task Falls_back_to_manager_Restart_for_non_iis()
    {
        var mgr = Substitute.For<IWebAppManager>();
        mgr.RestartAsync(Arg.Any<WebAppDescriptor>(), Arg.Any<CancellationToken>())
           .Returns(Result.Ok());

        var factory = Substitute.For<IWebAppManagerFactory>();
        factory.Resolve(WebAppType.Kestrel).Returns(mgr);

        var s = new RecycleCacheReset(factory, TestLogger.For<RecycleCacheReset>());
        var app = new WebAppDescriptor { Id = "a", Type = WebAppType.Kestrel };

        var r = await s.ExecuteAsync(app, CancellationToken.None);

        Assert.True(r.IsSuccess);
        await mgr.Received(1).RestartAsync(app, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Falls_back_to_manager_Restart_for_iis_when_no_pool_configured()
    {
        var iisMgr = Substitute.For<IWebAppManager>();
        iisMgr.RestartAsync(Arg.Any<WebAppDescriptor>(), Arg.Any<CancellationToken>())
              .Returns(Result.Ok());

        var factory = Substitute.For<IWebAppManagerFactory>();
        factory.Resolve(WebAppType.Iis).Returns(iisMgr);

        var s = new RecycleCacheReset(factory, TestLogger.For<RecycleCacheReset>());
        var app = new WebAppDescriptor
        {
            Id = "site-only",
            Type = WebAppType.Iis,
            IisSiteName = "Default Web Site"
            // no IisAppPoolName
        };

        var r = await s.ExecuteAsync(app, CancellationToken.None);

        Assert.True(r.IsSuccess);
        await iisMgr.Received(1).RestartAsync(app, Arg.Any<CancellationToken>());
    }
}

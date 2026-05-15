namespace WindowsWebServiceManager.Tests;

using WindowsWebServiceManager.Services;
using WindowsWebServiceManager.Tests.Helpers;
using Xunit;

public class IisDiscoveryServiceTests
{
    [Fact]
    public void Does_not_throw_when_iis_not_installed_or_not_admin()
    {
        // The factory probes the real ServerManager — this can fail with
        // UnauthorizedAccess or COM errors. The service must swallow those
        // and return an empty list rather than blowing up startup.
        var svc = new IisDiscoveryService(TestLogger.For<IisDiscoveryService>());
        var apps = svc.DiscoverApplications();
        Assert.NotNull(apps);
    }
}

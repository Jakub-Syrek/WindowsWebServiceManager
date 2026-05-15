namespace WindowsWebServiceManager.Tests;

using NSubstitute;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Services;
using Xunit;

public class WebAppManagerFactoryTests
{
    [Fact]
    public void Resolves_manager_by_supported_type()
    {
        var iis = Stub(WebAppType.Iis);
        var ker = Stub(WebAppType.Kestrel);
        var svc = Stub(WebAppType.WindowsService);
        var dk  = Stub(WebAppType.Docker);

        var factory = new WebAppManagerFactory(new[] { iis, ker, svc, dk });

        Assert.Same(iis, factory.Resolve(WebAppType.Iis));
        Assert.Same(ker, factory.Resolve(WebAppType.Kestrel));
        Assert.Same(svc, factory.Resolve(WebAppType.WindowsService));
        Assert.Same(dk,  factory.Resolve(WebAppType.Docker));
    }

    [Fact]
    public void Throws_when_type_not_registered()
    {
        var factory = new WebAppManagerFactory(new[] { Stub(WebAppType.Iis) });
        Assert.Throws<UnsupportedOperationException>(() => factory.Resolve(WebAppType.Docker));
    }

    private static IWebAppManager Stub(WebAppType type)
    {
        var m = Substitute.For<IWebAppManager>();
        m.SupportedType.Returns(type);
        return m;
    }
}

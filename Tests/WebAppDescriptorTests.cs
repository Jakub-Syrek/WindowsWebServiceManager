namespace WindowsWebServiceManager.Tests;

using System.Linq;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using Xunit;

public class WebAppDescriptorTests
{
    [Fact]
    public void Recycle_is_always_available()
    {
        var d = new WebAppDescriptor { Id = "a", Type = WebAppType.Kestrel };
        Assert.Contains(CacheResetMethod.Recycle, d.AvailableCacheMethods());
    }

    [Fact]
    public void Http_method_appears_only_when_endpoint_configured()
    {
        var without = new WebAppDescriptor { Id = "a" };
        Assert.DoesNotContain(CacheResetMethod.HttpEndpoint, without.AvailableCacheMethods());

        var with = new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { HttpEndpoint = new HttpCacheEndpoint { Url = "http://x/y" } }
        };
        Assert.Contains(CacheResetMethod.HttpEndpoint, with.AvailableCacheMethods());
    }

    [Fact]
    public void PurgeFiles_method_appears_only_when_path_configured()
    {
        var without = new WebAppDescriptor { Id = "a" };
        Assert.DoesNotContain(CacheResetMethod.PurgeFiles, without.AvailableCacheMethods());

        var with = new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { PurgePath = @"C:\tmp\cache" }
        };
        Assert.Contains(CacheResetMethod.PurgeFiles, with.AvailableCacheMethods());
    }

    [Fact]
    public void All_three_methods_when_fully_configured()
    {
        var d = new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig
            {
                HttpEndpoint = new HttpCacheEndpoint { Url = "http://x/y" },
                PurgePath = @"C:\tmp\cache"
            }
        };
        var methods = d.AvailableCacheMethods().ToHashSet();
        Assert.Equal(3, methods.Count);
        Assert.Contains(CacheResetMethod.Recycle, methods);
        Assert.Contains(CacheResetMethod.HttpEndpoint, methods);
        Assert.Contains(CacheResetMethod.PurgeFiles, methods);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Whitespace_or_null_endpoint_url_does_not_enable_http_method(string? url)
    {
        var d = new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { HttpEndpoint = new HttpCacheEndpoint { Url = url ?? string.Empty } }
        };
        Assert.DoesNotContain(CacheResetMethod.HttpEndpoint, d.AvailableCacheMethods());
    }
}

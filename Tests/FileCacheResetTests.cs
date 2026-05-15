namespace WindowsWebServiceManager.Tests;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services.CacheReset;
using WindowsWebServiceManager.Tests.Helpers;
using Xunit;

public class FileCacheResetTests : IDisposable
{
    private readonly string _tempRoot;

    public FileCacheResetTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), "wwsm-test-" + Path.GetRandomFileName());
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempRoot, recursive: true); } catch { /* best-effort */ }
    }

    [Fact]
    public void IsApplicable_requires_purge_path()
    {
        var s = new FileCacheReset(TestLogger.For<FileCacheReset>());
        Assert.False(s.IsApplicable(new WebAppDescriptor { Id = "a" }));
        Assert.True(s.IsApplicable(new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { PurgePath = _tempRoot }
        }));
    }

    [Fact]
    public async Task Purges_files_and_subdirectories_but_preserves_root()
    {
        File.WriteAllText(Path.Combine(_tempRoot, "a.txt"), "1");
        File.WriteAllText(Path.Combine(_tempRoot, "b.bin"), "2");
        var sub = Path.Combine(_tempRoot, "deep");
        Directory.CreateDirectory(sub);
        File.WriteAllText(Path.Combine(sub, "c.log"), "3");

        var s = new FileCacheReset(TestLogger.For<FileCacheReset>());
        var r = await s.ExecuteAsync(new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { PurgePath = _tempRoot }
        }, CancellationToken.None);

        Assert.True(r.IsSuccess);
        Assert.True(Directory.Exists(_tempRoot));
        Assert.Empty(Directory.GetFileSystemEntries(_tempRoot));
    }

    [Fact]
    public async Task Returns_failure_when_path_missing()
    {
        var s = new FileCacheReset(TestLogger.For<FileCacheReset>());
        var r = await s.ExecuteAsync(new WebAppDescriptor
        {
            Id = "a",
            Cache = new CacheConfig { PurgePath = Path.Combine(_tempRoot, "nope") }
        }, CancellationToken.None);
        Assert.True(r.IsFailure);
    }

    [Fact]
    public async Task Returns_failure_when_path_not_configured()
    {
        var s = new FileCacheReset(TestLogger.For<FileCacheReset>());
        var r = await s.ExecuteAsync(new WebAppDescriptor { Id = "a" }, CancellationToken.None);
        Assert.True(r.IsFailure);
    }
}

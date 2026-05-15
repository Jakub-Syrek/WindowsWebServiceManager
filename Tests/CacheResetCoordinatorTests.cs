namespace WindowsWebServiceManager.Tests;

using System.Threading;
using System.Threading.Tasks;
using NSubstitute;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services.CacheReset;
using Xunit;

public class CacheResetCoordinatorTests
{
    [Fact]
    public void AvailableFor_includes_only_applicable_strategies()
    {
        var app = new WebAppDescriptor { Id = "a" };
        var coord = new CacheResetCoordinator(new[]
        {
            (ICacheResetStrategy)new FakeStrategy(CacheResetMethod.Recycle, applicable: true),
            new FakeStrategy(CacheResetMethod.HttpEndpoint, applicable: false),
            new FakeStrategy(CacheResetMethod.PurgeFiles, applicable: false),
        });

        Assert.Equal(new[] { CacheResetMethod.Recycle }, coord.AvailableFor(app));
    }

    [Fact]
    public async Task ExecuteAsync_dispatches_to_strategy()
    {
        var executed = false;
        var coord = new CacheResetCoordinator(new[]
        {
            (ICacheResetStrategy)new FakeStrategy(
                CacheResetMethod.Recycle,
                applicable: true,
                action: () => { executed = true; return Result.Ok(); }),
        });

        var r = await coord.ExecuteAsync(new WebAppDescriptor { Id = "a" }, CacheResetMethod.Recycle, CancellationToken.None);
        Assert.True(r.IsSuccess);
        Assert.True(executed);
    }

    [Fact]
    public async Task ExecuteAsync_returns_failure_when_method_unknown()
    {
        var coord = new CacheResetCoordinator(new[]
        {
            (ICacheResetStrategy)new FakeStrategy(CacheResetMethod.Recycle, applicable: true),
        });

        var r = await coord.ExecuteAsync(new WebAppDescriptor { Id = "a" }, CacheResetMethod.HttpEndpoint, CancellationToken.None);
        Assert.True(r.IsFailure);
    }

    [Fact]
    public async Task ExecuteAsync_returns_failure_when_method_not_applicable()
    {
        var coord = new CacheResetCoordinator(new[]
        {
            (ICacheResetStrategy)new FakeStrategy(CacheResetMethod.HttpEndpoint, applicable: false),
        });

        var r = await coord.ExecuteAsync(new WebAppDescriptor { Id = "a" }, CacheResetMethod.HttpEndpoint, CancellationToken.None);
        Assert.True(r.IsFailure);
    }

    private sealed class FakeStrategy : ICacheResetStrategy
    {
        private readonly bool _applicable;
        private readonly System.Func<Result> _action;

        public FakeStrategy(CacheResetMethod method, bool applicable, System.Func<Result>? action = null)
        {
            Method = method;
            _applicable = applicable;
            _action = action ?? (() => Result.Ok());
        }

        public CacheResetMethod Method { get; }
        public bool IsApplicable(WebAppDescriptor app) => _applicable;
        public Task<Result> ExecuteAsync(WebAppDescriptor app, CancellationToken ct) => Task.FromResult(_action());
    }
}

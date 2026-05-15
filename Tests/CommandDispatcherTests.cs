namespace WindowsWebServiceManager.Tests;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using WindowsWebServiceManager.Cli;
using WindowsWebServiceManager.Cli.Commands;
using Xunit;

public class CommandDispatcherTests
{
    [Fact]
    public async Task Help_verb_returns_zero()
    {
        var (dispatcher, _) = Build();
        var code = await dispatcher.DispatchAsync(new[] { "help" }, CancellationToken.None);
        Assert.Equal(0, code);
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("/?")]
    public async Task Help_aliases_return_zero(string arg)
    {
        var (dispatcher, _) = Build();
        var code = await dispatcher.DispatchAsync(new[] { arg }, CancellationToken.None);
        Assert.Equal(0, code);
    }

    [Fact]
    public async Task No_args_prints_help_and_returns_zero()
    {
        var (dispatcher, _) = Build();
        var code = await dispatcher.DispatchAsync(System.Array.Empty<string>(), CancellationToken.None);
        Assert.Equal(0, code);
    }

    [Fact]
    public async Task Unknown_verb_returns_non_zero()
    {
        var (dispatcher, _) = Build();
        var code = await dispatcher.DispatchAsync(new[] { "fubar" }, CancellationToken.None);
        Assert.NotEqual(0, code);
    }

    private static (CommandDispatcher dispatcher, IServiceProvider provider) Build()
    {
        // Build a minimal service provider — dispatcher only resolves command types
        // it has a verb match for. Help/unknown paths construct their commands inline,
        // so an empty provider is sufficient.
        var services = new ServiceCollection();
        services.AddSingleton<ConsoleRenderer>();
        var provider = services.BuildServiceProvider();
        var renderer = provider.GetRequiredService<ConsoleRenderer>();
        return (new CommandDispatcher(provider, renderer), provider);
    }
}

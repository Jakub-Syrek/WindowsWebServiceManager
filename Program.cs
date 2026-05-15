using System;
using System.Threading;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WindowsWebServiceManager;
using WindowsWebServiceManager.Cli;

/// <summary>
/// Entry point for Windows Web Service Manager CLI.
/// Mirrors the DI / Hosting pattern used by sibling projects (WindowsServiceManager, etc.).
/// </summary>
internal static class Program
{
    private static async System.Threading.Tasks.Task<int> Main(string[] args)
    {
        using var host = Host.CreateDefaultBuilder(args)
            .UseContentRoot(AppContext.BaseDirectory)
            .ConfigureLogging(lb =>
            {
                lb.ClearProviders();
                lb.AddSimpleConsole(o =>
                {
                    o.SingleLine = true;
                    o.TimestampFormat = "HH:mm:ss ";
                });
                lb.SetMinimumLevel(LogLevel.Warning);
            })
            .ConfigureServices((context, services) =>
            {
                services.AddWebServiceManagement(context.Configuration);
            })
            .Build();

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var dispatcher = host.Services.GetRequiredService<CommandDispatcher>();
        return await dispatcher.DispatchAsync(args, cts.Token);
    }
}

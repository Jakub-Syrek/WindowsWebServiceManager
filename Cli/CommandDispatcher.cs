namespace WindowsWebServiceManager.Cli;

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using WindowsWebServiceManager.Cli.Commands;

public sealed class CommandDispatcher
{
    private readonly IServiceProvider _provider;
    private readonly ConsoleRenderer _renderer;

    public CommandDispatcher(IServiceProvider provider, ConsoleRenderer renderer)
    {
        _provider = provider;
        _renderer = renderer;
    }

    public async Task<int> DispatchAsync(string[] args, CancellationToken ct)
    {
        if (args.Length == 0)
        {
            PrintHelp();
            return 0;
        }

        var verb = args[0].ToLowerInvariant();
        var rest = new string[args.Length - 1];
        Array.Copy(args, 1, rest, 0, rest.Length);

        ICliCommand cmd = verb switch
        {
            "list" or "ls" => _provider.GetRequiredService<ListCommand>(),
            "status" => _provider.GetRequiredService<StatusCommand>(),
            "start" => _provider.GetRequiredService<StartCommand>(),
            "stop" => _provider.GetRequiredService<StopCommand>(),
            "restart" => _provider.GetRequiredService<RestartCommand>(),
            "clear-cache" or "clearcache" or "reset-cache" => _provider.GetRequiredService<ClearCacheCommand>(),
            "help" or "--help" or "-h" or "/?" => new HelpCommand(),
            _ => new UnknownCommand(verb)
        };

        try
        {
            return await cmd.ExecuteAsync(rest, ct);
        }
        catch (Exception ex)
        {
            _renderer.Failure(ex.Message);
            return 1;
        }
    }

    private static void PrintHelp() => new HelpCommand().ExecuteAsync(Array.Empty<string>(), CancellationToken.None).GetAwaiter().GetResult();
}

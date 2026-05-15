namespace WindowsWebServiceManager.Cli.Commands;

using System.Threading;
using System.Threading.Tasks;
using Spectre.Console;

public sealed class HelpCommand : ICliCommand
{
    public Task<int> ExecuteAsync(string[] args, CancellationToken ct)
    {
        AnsiConsole.MarkupLine("[bold]Windows Web Service Manager (wwsm)[/]");
        AnsiConsole.MarkupLine("Manage IIS, Kestrel, Windows-service-hosted web apps, and Docker containers.");
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("[bold]Usage:[/]");
        AnsiConsole.MarkupLine("  wwsm list");
        AnsiConsole.MarkupLine("  wwsm status <id|all>");
        AnsiConsole.MarkupLine("  wwsm start <id>");
        AnsiConsole.MarkupLine("  wwsm stop <id>");
        AnsiConsole.MarkupLine("  wwsm restart <id>");
        AnsiConsole.MarkupLine("  wwsm clear-cache <id> [[--method recycle|http|purge-files]]");
        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine("Applications are read from [yellow]appsettings.json[/] under [yellow]WebServiceManager:Applications[/]");
        AnsiConsole.MarkupLine("plus IIS auto-discovery (toggle [yellow]WebServiceManager:IisAutoDiscovery[/]).");
        return Task.FromResult(0);
    }
}

public sealed class UnknownCommand : ICliCommand
{
    private readonly string _verb;
    public UnknownCommand(string verb) { _verb = verb; }

    public Task<int> ExecuteAsync(string[] args, CancellationToken ct)
    {
        AnsiConsole.MarkupLine($"[red]Unknown command:[/] {Markup.Escape(_verb)}");
        return new HelpCommand().ExecuteAsync(args, ct).ContinueWith(_ => 2, ct);
    }
}

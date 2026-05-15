namespace WindowsWebServiceManager.Cli;

using System.Collections.Generic;
using Spectre.Console;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class ConsoleRenderer
{
    public void RenderList(IReadOnlyList<WebAppState> states)
    {
        var table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("Id");
        table.AddColumn("Name");
        table.AddColumn("Type");
        table.AddColumn("Status");
        table.AddColumn("PID");
        table.AddColumn("Health");
        table.AddColumn("Detail");

        foreach (var s in states)
        {
            table.AddRow(
                Escape(s.Descriptor.Id),
                Escape(s.Descriptor.Name),
                s.Descriptor.Type.ToString(),
                Colorize(s.Status),
                s.ProcessId?.ToString() ?? "-",
                FormatHealth(s),
                Escape(s.Detail ?? string.Empty));
        }
        AnsiConsole.Write(table);
    }

    public void RenderStatus(WebAppState s)
    {
        var grid = new Grid().AddColumn().AddColumn();
        grid.AddRow("Id", Escape(s.Descriptor.Id));
        grid.AddRow("Name", Escape(s.Descriptor.Name));
        grid.AddRow("Type", s.Descriptor.Type.ToString());
        grid.AddRow("Status", Colorize(s.Status));
        if (s.Descriptor.HealthUrl != null) grid.AddRow("HealthUrl", Escape(s.Descriptor.HealthUrl));
        grid.AddRow("PID", s.ProcessId?.ToString() ?? "-");
        grid.AddRow("StartTime", s.StartTime?.ToString("u") ?? "-");
        grid.AddRow("HealthOk", s.HealthHttpOk?.ToString() ?? "-");
        grid.AddRow("HealthHttp", s.HealthHttpStatus?.ToString() ?? "-");
        if (s.Detail != null) grid.AddRow("Detail", Escape(s.Detail));
        AnsiConsole.Write(grid);
    }

    public void Success(string message) => AnsiConsole.MarkupLine($"[green]OK[/] {Escape(message)}");
    public void Failure(string message) => AnsiConsole.MarkupLine($"[red]FAIL[/] {Escape(message)}");
    public void Info(string message) => AnsiConsole.MarkupLine($"[grey]{Escape(message)}[/]");

    public CacheResetMethod? PromptCacheMethod(IReadOnlyList<CacheResetMethod> available)
    {
        if (available.Count == 0) return null;
        return AnsiConsole.Prompt(
            new SelectionPrompt<CacheResetMethod>()
                .Title("Select cache reset method:")
                .AddChoices(available)
                .UseConverter(Describe));
    }

    private static string Describe(CacheResetMethod m) => m switch
    {
        CacheResetMethod.Recycle => "recycle (restart host / recycle pool)",
        CacheResetMethod.HttpEndpoint => "http (POST configured admin endpoint)",
        CacheResetMethod.PurgeFiles => "purge-files (delete contents of cache directory)",
        _ => m.ToString()
    };

    private static string Colorize(WebAppStatus s) => s switch
    {
        WebAppStatus.Running => "[green]Running[/]",
        WebAppStatus.Stopped => "[grey]Stopped[/]",
        WebAppStatus.Starting => "[yellow]Starting[/]",
        WebAppStatus.Stopping => "[yellow]Stopping[/]",
        WebAppStatus.Unhealthy => "[red]Unhealthy[/]",
        WebAppStatus.NotFound => "[red]NotFound[/]",
        _ => "[grey]Unknown[/]"
    };

    private static string FormatHealth(WebAppState s)
    {
        if (s.HealthHttpStatus.HasValue)
            return s.HealthHttpOk == true
                ? $"[green]{s.HealthHttpStatus}[/]"
                : $"[red]{s.HealthHttpStatus}[/]";
        return "-";
    }

    private static string Escape(string s) => Markup.Escape(s);
}

namespace WindowsWebServiceManager.Cli.Commands;

using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Services;

public sealed class RestartCommand : ICliCommand
{
    private readonly IWebAppRepository _repo;
    private readonly IWebAppManagerFactory _factory;
    private readonly ConsoleRenderer _renderer;

    public RestartCommand(IWebAppRepository repo, IWebAppManagerFactory factory, ConsoleRenderer renderer)
    {
        _repo = repo;
        _factory = factory;
        _renderer = renderer;
    }

    public async Task<int> ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (args.Length == 0) { _renderer.Failure("Usage: wwsm restart <id>"); return 2; }
        var app = await _repo.FindAsync(args[0], ct);
        if (app == null) { _renderer.Failure($"Application '{args[0]}' not found"); return 1; }

        var r = await _factory.Resolve(app.Type).RestartAsync(app, ct);
        return r.Match(
            () => { _renderer.Success($"Restarted {app.Id}"); return 0; },
            (_, m) => { _renderer.Failure(m); return 1; });
    }
}

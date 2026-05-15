namespace WindowsWebServiceManager.Cli.Commands;

using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Services;

public sealed class StatusCommand : ICliCommand
{
    private readonly IWebAppRepository _repo;
    private readonly IWebAppManagerFactory _factory;
    private readonly ConsoleRenderer _renderer;
    private readonly ListCommand _list;

    public StatusCommand(
        IWebAppRepository repo,
        IWebAppManagerFactory factory,
        ConsoleRenderer renderer,
        ListCommand list)
    {
        _repo = repo;
        _factory = factory;
        _renderer = renderer;
        _list = list;
    }

    public async Task<int> ExecuteAsync(string[] args, CancellationToken ct)
    {
        if (args.Length == 0 || args[0].Equals("all", System.StringComparison.OrdinalIgnoreCase))
            return await _list.ExecuteAsync(System.Array.Empty<string>(), ct);

        var id = args[0];
        var app = await _repo.FindAsync(id, ct);
        if (app == null)
        {
            _renderer.Failure($"Application '{id}' not found");
            return 1;
        }

        var mgr = _factory.Resolve(app.Type);
        var r = await mgr.GetStateAsync(app, ct);
        return r.Match(
            state => { _renderer.RenderStatus(state); return 0; },
            (_, msg) => { _renderer.Failure(msg); return 1; });
    }
}

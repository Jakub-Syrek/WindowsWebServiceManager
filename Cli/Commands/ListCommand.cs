namespace WindowsWebServiceManager.Cli.Commands;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services;

public sealed class ListCommand : ICliCommand
{
    private readonly IWebAppRepository _repo;
    private readonly IWebAppManagerFactory _factory;
    private readonly ConsoleRenderer _renderer;

    public ListCommand(IWebAppRepository repo, IWebAppManagerFactory factory, ConsoleRenderer renderer)
    {
        _repo = repo;
        _factory = factory;
        _renderer = renderer;
    }

    public async Task<int> ExecuteAsync(string[] args, CancellationToken ct)
    {
        var apps = await _repo.GetAllAsync(ct);
        var states = new List<WebAppState>(apps.Count);

        foreach (var app in apps)
        {
            var mgr = _factory.Resolve(app.Type);
            var r = await mgr.GetStateAsync(app, ct);
            states.Add(r switch
            {
                Result<WebAppState>.Success s => s.Value,
                Result<WebAppState>.Failure f => new WebAppState(app, WebAppStatus.Unknown, null, null, null, null, f.Message),
                _ => new WebAppState(app, WebAppStatus.Unknown, null, null, null, null, null)
            });
        }

        _renderer.RenderList(states);
        return 0;
    }
}

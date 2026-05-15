namespace WindowsWebServiceManager.Services;

using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

/// <summary>
/// Strategy for managing one hosting model. Implementations exist per
/// <see cref="WebAppType"/> and are selected by <see cref="IWebAppManagerFactory"/>.
/// </summary>
public interface IWebAppManager
{
    WebAppType SupportedType { get; }

    Task<Result<WebAppState>> GetStateAsync(WebAppDescriptor app, CancellationToken ct);
    Task<Result> StartAsync(WebAppDescriptor app, CancellationToken ct);
    Task<Result> StopAsync(WebAppDescriptor app, CancellationToken ct);
    Task<Result> RestartAsync(WebAppDescriptor app, CancellationToken ct);
}

public interface IWebAppManagerFactory
{
    IWebAppManager Resolve(WebAppType type);
}

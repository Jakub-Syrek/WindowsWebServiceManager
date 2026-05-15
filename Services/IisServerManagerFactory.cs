namespace WindowsWebServiceManager.Services;

using System;
using Microsoft.Extensions.Options;
using Microsoft.Web.Administration;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public sealed class IisServerManagerFactory : IIisServerManagerFactory
{
    private readonly WebServiceManagerOptions _options;
    private readonly IWindowsImpersonator _impersonator;

    public IisServerManagerFactory(
        IOptions<WebServiceManagerOptions> options,
        IWindowsImpersonator impersonator)
    {
        _options = options.Value;
        _impersonator = impersonator;
    }

    public ServerManager Create(WebAppDescriptor app)
    {
        var remote = !string.IsNullOrWhiteSpace(app.MachineName)
                     && app.MachineName != "."
                     && !app.MachineName!.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase);

        if (!remote) return new ServerManager();

        var sa = _options.ServiceAccount;
        if (!sa.HasWindowsCredentials)
            throw new InvalidOperationException(
                $"Remote IIS target '{app.MachineName}' requires a configured service account (set {ServiceAccountOptions.EnvUser}/{ServiceAccountOptions.EnvPassword}).");

        return _impersonator.Run(
            sa.ToNetworkCredential(),
            () => ServerManager.OpenRemote(app.MachineName!));
    }
}

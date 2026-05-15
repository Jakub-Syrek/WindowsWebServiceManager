namespace WindowsWebServiceManager.Services;

using Microsoft.Web.Administration;
using WindowsWebServiceManager.Models;

/// <summary>
/// Abstracts construction of <see cref="ServerManager"/> so callers can target the
/// local box or a remote one (under the configured service account), and so tests
/// can substitute. Implementations must return a disposable instance the caller owns.
/// </summary>
public interface IIisServerManagerFactory
{
    ServerManager Create(WebAppDescriptor app);
}

namespace WindowsWebServiceManager.Services;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Models;

public interface IWebAppRepository
{
    Task<IReadOnlyList<WebAppDescriptor>> GetAllAsync(CancellationToken ct);
    Task<WebAppDescriptor?> FindAsync(string id, CancellationToken ct);
}

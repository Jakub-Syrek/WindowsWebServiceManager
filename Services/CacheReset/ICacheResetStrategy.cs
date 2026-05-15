namespace WindowsWebServiceManager.Services.CacheReset;

using System.Threading;
using System.Threading.Tasks;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

public interface ICacheResetStrategy
{
    CacheResetMethod Method { get; }

    bool IsApplicable(WebAppDescriptor app);

    Task<Result> ExecuteAsync(WebAppDescriptor app, CancellationToken ct);
}

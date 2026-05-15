namespace WindowsWebServiceManager.Cli.Commands;

using System.Threading;
using System.Threading.Tasks;

public interface ICliCommand
{
    Task<int> ExecuteAsync(string[] args, CancellationToken ct);
}

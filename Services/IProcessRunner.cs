namespace WindowsWebServiceManager.Services;

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

public interface IProcessRunner
{
    Task<ProcessRunResult> RunAsync(
        string fileName,
        string arguments,
        IReadOnlyDictionary<string, string?>? environment,
        CancellationToken ct);
}

public sealed record ProcessRunResult(int ExitCode, string Stdout, string Stderr);

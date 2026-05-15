namespace WindowsWebServiceManager.Services;

using System;
using System.Net;
using System.Threading.Tasks;

/// <summary>
/// Runs a block of work under the security context of an alternate Windows user.
/// Used by the Windows-service manager when remote service control is requested
/// with explicit credentials.
/// </summary>
public interface IWindowsImpersonator
{
    Task<T> RunAsync<T>(NetworkCredential credential, Func<Task<T>> action);
    Task RunAsync(NetworkCredential credential, Func<Task> action);
    T Run<T>(NetworkCredential credential, Func<T> action);
    void Run(NetworkCredential credential, Action action);
}

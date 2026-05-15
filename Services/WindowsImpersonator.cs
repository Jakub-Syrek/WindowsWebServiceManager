namespace WindowsWebServiceManager.Services;

using System;
using System.ComponentModel;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

/// <summary>
/// Default <see cref="IWindowsImpersonator"/> backed by <c>LogonUser</c> +
/// <see cref="WindowsIdentity.RunImpersonated(SafeAccessTokenHandle, Action)"/>.
/// </summary>
public sealed class WindowsImpersonator : IWindowsImpersonator
{
    private const int LOGON32_LOGON_NEW_CREDENTIALS = 9;
    private const int LOGON32_PROVIDER_WINNT50 = 3;

    [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool LogonUser(
        string lpszUsername,
        string? lpszDomain,
        string lpszPassword,
        int dwLogonType,
        int dwLogonProvider,
        out SafeAccessTokenHandle phToken);

    public Task<T> RunAsync<T>(NetworkCredential credential, Func<Task<T>> action)
    {
        using var token = Logon(credential);
        return WindowsIdentity.RunImpersonated(token, action);
    }

    public Task RunAsync(NetworkCredential credential, Func<Task> action)
    {
        using var token = Logon(credential);
        return WindowsIdentity.RunImpersonated(token, action);
    }

    public T Run<T>(NetworkCredential credential, Func<T> action)
    {
        using var token = Logon(credential);
        return WindowsIdentity.RunImpersonated(token, action);
    }

    public void Run(NetworkCredential credential, Action action)
    {
        using var token = Logon(credential);
        WindowsIdentity.RunImpersonated(token, action);
    }

    private static SafeAccessTokenHandle Logon(NetworkCredential credential)
    {
        if (string.IsNullOrWhiteSpace(credential.UserName))
            throw new ArgumentException("Username required", nameof(credential));

        if (!LogonUser(
                credential.UserName,
                string.IsNullOrEmpty(credential.Domain) ? null : credential.Domain,
                credential.Password,
                LOGON32_LOGON_NEW_CREDENTIALS,
                LOGON32_PROVIDER_WINNT50,
                out var token))
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "LogonUser failed");
        }
        return token;
    }
}

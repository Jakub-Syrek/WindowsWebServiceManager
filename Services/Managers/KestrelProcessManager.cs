namespace WindowsWebServiceManager.Services.Managers;

using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

/// <summary>
/// Manages a Kestrel / self-hosted .NET process by ExecutablePath.
/// Status is derived by matching running processes whose MainModule path
/// equals the configured ExecutablePath (case-insensitive on Windows).
/// </summary>
public sealed class KestrelProcessManager : IWebAppManager
{
    private readonly ILogger<KestrelProcessManager> _logger;
    private readonly IHealthCheckService _health;

    public KestrelProcessManager(ILogger<KestrelProcessManager> logger, IHealthCheckService health)
    {
        _logger = logger;
        _health = health;
    }

    public WebAppType SupportedType => WebAppType.Kestrel;

    public async Task<Result<WebAppState>> GetStateAsync(WebAppDescriptor app, CancellationToken ct)
    {
        try
        {
            var proc = FindProcess(app);
            if (proc == null)
            {
                return new Result<WebAppState>.Success(
                    new WebAppState(app, WebAppStatus.Stopped, null, null, null, null, "no matching process"));
            }

            HealthCheckResult? hc = null;
            if (!string.IsNullOrWhiteSpace(app.HealthUrl))
                hc = await _health.CheckAsync(app.HealthUrl!, app.HttpAuthorizationHeader, ct);

            var status = hc switch
            {
                null => WebAppStatus.Running,
                { Ok: true } => WebAppStatus.Running,
                _ => WebAppStatus.Unhealthy
            };

            return new Result<WebAppState>.Success(
                new WebAppState(app, status, proc.Id, SafeStartTime(proc), hc?.Ok, hc?.StatusCode, hc?.Error));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kestrel state lookup failed for {AppId}", app.Id);
            return new Result<WebAppState>.Failure(ex, ex.Message);
        }
    }

    public Task<Result> StartAsync(WebAppDescriptor app, CancellationToken ct)
    {
        if (app.Process == null || string.IsNullOrWhiteSpace(app.Process.ExecutablePath))
            return Task.FromResult(Result.Fail("Kestrel descriptor requires Process.ExecutablePath"));

        try
        {
            var existing = FindProcess(app);
            if (existing != null)
                return Task.FromResult(Result.Fail($"Process already running (PID {existing.Id})"));

            var psi = new ProcessStartInfo
            {
                FileName = app.Process.ExecutablePath,
                Arguments = app.Process.Arguments ?? string.Empty,
                WorkingDirectory = app.Process.WorkingDirectory
                    ?? Path.GetDirectoryName(app.Process.ExecutablePath)
                    ?? Environment.CurrentDirectory,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            Process.Start(psi);
            return Task.FromResult(Result.Ok());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kestrel start failed for {AppId}", app.Id);
            return Task.FromResult(Result.Fail(ex, $"Start failed: {ex.Message}"));
        }
    }

    public async Task<Result> StopAsync(WebAppDescriptor app, CancellationToken ct)
    {
        try
        {
            var proc = FindProcess(app);
            if (proc == null) return Result.Ok();

            proc.CloseMainWindow();
            if (!proc.WaitForExit(3000))
            {
                proc.Kill(entireProcessTree: true);
                proc.WaitForExit(3000);
            }
            await Task.Yield();
            return Result.Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Kestrel stop failed for {AppId}", app.Id);
            return Result.Fail(ex, $"Stop failed: {ex.Message}");
        }
    }

    public async Task<Result> RestartAsync(WebAppDescriptor app, CancellationToken ct)
    {
        var stop = await StopAsync(app, ct);
        if (stop is Result.Failure) return stop;
        await Task.Delay(500, ct);
        return await StartAsync(app, ct);
    }

    private Process? FindProcess(WebAppDescriptor app)
    {
        var exe = app.Process?.ExecutablePath;
        if (string.IsNullOrWhiteSpace(exe)) return null;

        var fullPath = Path.GetFullPath(exe);
        var name = Path.GetFileNameWithoutExtension(exe);

        return Process.GetProcessesByName(name)
            .FirstOrDefault(p =>
            {
                try { return string.Equals(p.MainModule?.FileName, fullPath, StringComparison.OrdinalIgnoreCase); }
                catch { return false; }
            });
    }

    private static DateTime? SafeStartTime(Process p)
    {
        try { return p.StartTime; }
        catch { return null; }
    }
}

namespace WindowsWebServiceManager.Services.CacheReset;

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using WindowsWebServiceManager.Common;
using WindowsWebServiceManager.Models;

/// <summary>
/// Cache reset by purging the contents of a configured directory.
/// Deletes files and subdirectories but preserves the root folder itself.
/// </summary>
public sealed class FileCacheReset : ICacheResetStrategy
{
    private readonly ILogger<FileCacheReset> _logger;

    public FileCacheReset(ILogger<FileCacheReset> logger)
    {
        _logger = logger;
    }

    public CacheResetMethod Method => CacheResetMethod.PurgeFiles;

    public bool IsApplicable(WebAppDescriptor app) =>
        !string.IsNullOrWhiteSpace(app.Cache?.PurgePath);

    public Task<Result> ExecuteAsync(WebAppDescriptor app, CancellationToken ct)
    {
        var path = app.Cache?.PurgePath;
        if (string.IsNullOrWhiteSpace(path))
            return Task.FromResult(Result.Fail("PurgePath not configured"));

        try
        {
            if (!Directory.Exists(path))
                return Task.FromResult(Result.Fail($"PurgePath does not exist: {path}"));

            int files = 0;
            foreach (var file in Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories))
            {
                ct.ThrowIfCancellationRequested();
                try { File.Delete(file); files++; }
                catch (Exception ex) { _logger.LogWarning(ex, "Failed to delete {File}", file); }
            }

            foreach (var dir in Directory.EnumerateDirectories(path))
            {
                try { Directory.Delete(dir, recursive: true); }
                catch (Exception ex) { _logger.LogWarning(ex, "Failed to delete {Dir}", dir); }
            }

            _logger.LogInformation("Purged {Count} files from {Path}", files, path);
            return Task.FromResult(Result.Ok());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "File cache purge failed for {AppId}", app.Id);
            return Task.FromResult(Result.Fail(ex, $"File cache purge failed: {ex.Message}"));
        }
    }
}

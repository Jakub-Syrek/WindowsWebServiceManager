namespace WindowsWebServiceManager.Models;

using System.Collections.Generic;
using WindowsWebServiceManager.Common;

/// <summary>
/// Describes a managed web application — bound from appsettings.json or
/// produced by an auto-discovery service (e.g. IIS).
/// </summary>
public sealed class WebAppDescriptor
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public WebAppType Type { get; set; }

    public string? HealthUrl { get; set; }

    /// <summary>
    /// Optional <c>Authorization</c> header value sent with the health-URL probe
    /// (falls back to <see cref="Common.ServiceAccountOptions.HttpAuthorizationHeader"/>).
    /// </summary>
    public string? HttpAuthorizationHeader { get; set; }

    public ProcessConfig? Process { get; set; }

    public string? ServiceName { get; set; }

    public string? ContainerName { get; set; }

    public string? IisSiteName { get; set; }
    public string? IisAppPoolName { get; set; }

    /// <summary>
    /// Optional remote machine name (or "." / null for local). Used by IIS and
    /// Windows-service managers; setting this opts the descriptor into remote mode.
    /// </summary>
    public string? MachineName { get; set; }

    /// <summary>
    /// Optional DOCKER_HOST override (e.g. "tcp://host:2375" or "ssh://user@host").
    /// Forwarded as an environment variable to the spawned <c>docker</c> CLI.
    /// </summary>
    public string? DockerHost { get; set; }

    public CacheConfig? Cache { get; set; }

    public IEnumerable<CacheResetMethod> AvailableCacheMethods()
    {
        yield return CacheResetMethod.Recycle;
        if (!string.IsNullOrWhiteSpace(Cache?.HttpEndpoint?.Url))
            yield return CacheResetMethod.HttpEndpoint;
        if (!string.IsNullOrWhiteSpace(Cache?.PurgePath))
            yield return CacheResetMethod.PurgeFiles;
    }
}

public sealed class ProcessConfig
{
    public string ExecutablePath { get; set; } = string.Empty;
    public string? WorkingDirectory { get; set; }
    public string? Arguments { get; set; }
}

public sealed class CacheConfig
{
    public HttpCacheEndpoint? HttpEndpoint { get; set; }
    public string? PurgePath { get; set; }
}

public sealed class HttpCacheEndpoint
{
    public string Url { get; set; } = string.Empty;
    public string Method { get; set; } = "POST";
    public string? AuthorizationHeader { get; set; }
}

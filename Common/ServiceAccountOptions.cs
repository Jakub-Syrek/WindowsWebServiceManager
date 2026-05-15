namespace WindowsWebServiceManager.Common;

using System;
using System.Net;

/// <summary>
/// Credentials used for remote operations and authenticated HTTP requests.
/// Populated from <c>WebServiceManager:ServiceAccount</c> in configuration or from
/// short-form environment variables (<c>WWSM_USER</c>, <c>WWSM_PASSWORD</c>,
/// <c>WWSM_DOMAIN</c>, <c>WWSM_HTTP_AUTH</c>) at startup. Environment variables win.
/// </summary>
public sealed class ServiceAccountOptions
{
    public const string EnvUser = "WWSM_USER";
    public const string EnvPassword = "WWSM_PASSWORD";
    public const string EnvDomain = "WWSM_DOMAIN";
    public const string EnvHttpAuth = "WWSM_HTTP_AUTH";

    public string? Username { get; set; }
    public string? Password { get; set; }
    public string? Domain { get; set; }

    /// <summary>
    /// Optional <c>Authorization</c> header value (e.g. <c>Bearer ...</c> or
    /// <c>Basic ...</c>) sent on outbound HTTP calls when a per-app value is absent.
    /// </summary>
    public string? HttpAuthorizationHeader { get; set; }

    public bool HasWindowsCredentials =>
        !string.IsNullOrWhiteSpace(Username) && !string.IsNullOrWhiteSpace(Password);

    public bool HasHttpAuth => !string.IsNullOrWhiteSpace(HttpAuthorizationHeader);

    public NetworkCredential ToNetworkCredential()
    {
        if (!HasWindowsCredentials)
            throw new InvalidOperationException("ServiceAccount is not configured with username/password.");
        return new NetworkCredential(Username, Password, Domain ?? string.Empty);
    }

    /// <summary>
    /// Returns a copy with any value not already set overridden by the matching
    /// environment variable. Existing non-empty values win over the environment
    /// only when <paramref name="environmentWins"/> is false.
    /// </summary>
    public ServiceAccountOptions ApplyEnvironment(Func<string, string?> getEnv, bool environmentWins = true)
    {
        string? Pick(string? current, string envName)
        {
            var envValue = getEnv(envName);
            if (string.IsNullOrEmpty(envValue)) return current;
            if (environmentWins) return envValue;
            return string.IsNullOrEmpty(current) ? envValue : current;
        }

        return new ServiceAccountOptions
        {
            Username = Pick(Username, EnvUser),
            Password = Pick(Password, EnvPassword),
            Domain = Pick(Domain, EnvDomain),
            HttpAuthorizationHeader = Pick(HttpAuthorizationHeader, EnvHttpAuth),
        };
    }
}

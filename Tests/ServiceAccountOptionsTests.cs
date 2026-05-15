namespace WindowsWebServiceManager.Tests;

using System;
using System.Collections.Generic;
using WindowsWebServiceManager.Common;
using Xunit;

public class ServiceAccountOptionsTests
{
    [Fact]
    public void HasWindowsCredentials_requires_username_and_password()
    {
        Assert.False(new ServiceAccountOptions().HasWindowsCredentials);
        Assert.False(new ServiceAccountOptions { Username = "u" }.HasWindowsCredentials);
        Assert.False(new ServiceAccountOptions { Password = "p" }.HasWindowsCredentials);
        Assert.True(new ServiceAccountOptions { Username = "u", Password = "p" }.HasWindowsCredentials);
    }

    [Fact]
    public void ToNetworkCredential_throws_when_missing_creds()
    {
        Assert.Throws<InvalidOperationException>(() => new ServiceAccountOptions().ToNetworkCredential());
    }

    [Fact]
    public void ToNetworkCredential_includes_optional_domain()
    {
        var nc = new ServiceAccountOptions { Username = "u", Password = "p", Domain = "CORP" }.ToNetworkCredential();
        Assert.Equal("u", nc.UserName);
        Assert.Equal("p", nc.Password);
        Assert.Equal("CORP", nc.Domain);
    }

    [Fact]
    public void ApplyEnvironment_with_environmentWins_overrides_existing()
    {
        var env = new Dictionary<string, string?>
        {
            [ServiceAccountOptions.EnvUser] = "envuser",
            [ServiceAccountOptions.EnvPassword] = "envpass",
            [ServiceAccountOptions.EnvDomain] = "envdom",
            [ServiceAccountOptions.EnvHttpAuth] = "Bearer envtoken",
        };

        var opts = new ServiceAccountOptions { Username = "configu", Password = "configp" }
            .ApplyEnvironment(k => env.TryGetValue(k, out var v) ? v : null);

        Assert.Equal("envuser", opts.Username);
        Assert.Equal("envpass", opts.Password);
        Assert.Equal("envdom", opts.Domain);
        Assert.Equal("Bearer envtoken", opts.HttpAuthorizationHeader);
    }

    [Fact]
    public void ApplyEnvironment_without_environmentWins_preserves_existing()
    {
        var env = new Dictionary<string, string?>
        {
            [ServiceAccountOptions.EnvUser] = "envuser",
            [ServiceAccountOptions.EnvPassword] = "envpass",
        };

        var opts = new ServiceAccountOptions { Username = "configu", Password = "configp" }
            .ApplyEnvironment(k => env.TryGetValue(k, out var v) ? v : null, environmentWins: false);

        Assert.Equal("configu", opts.Username);
        Assert.Equal("configp", opts.Password);
    }

    [Fact]
    public void ApplyEnvironment_fills_empty_fields_from_env_regardless_of_flag()
    {
        var env = new Dictionary<string, string?>
        {
            [ServiceAccountOptions.EnvDomain] = "FILLED",
        };

        var opts = new ServiceAccountOptions().ApplyEnvironment(
            k => env.TryGetValue(k, out var v) ? v : null,
            environmentWins: false);

        Assert.Equal("FILLED", opts.Domain);
    }

    [Fact]
    public void ApplyEnvironment_ignores_empty_env_values()
    {
        var env = new Dictionary<string, string?>
        {
            [ServiceAccountOptions.EnvUser] = "",
            [ServiceAccountOptions.EnvDomain] = null,
        };

        var opts = new ServiceAccountOptions { Username = "keep" }
            .ApplyEnvironment(k => env.TryGetValue(k, out var v) ? v : null);

        Assert.Equal("keep", opts.Username);
        Assert.Null(opts.Domain);
    }
}

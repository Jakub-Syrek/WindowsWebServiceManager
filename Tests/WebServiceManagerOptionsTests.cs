namespace WindowsWebServiceManager.Tests;

using System;
using WindowsWebServiceManager.Common;
using Xunit;

public class WebServiceManagerOptionsTests
{
    [Fact]
    public void Default_options_pass_validation()
    {
        var opts = new WebServiceManagerOptions();
        opts.Validate();
    }

    [Fact]
    public void Negative_health_timeout_throws()
    {
        var opts = new WebServiceManagerOptions { HealthCheck = new HealthCheckOptions { TimeoutSeconds = 0 } };
        Assert.Throws<ArgumentOutOfRangeException>(() => opts.Validate());
    }

    [Fact]
    public void Zero_state_transition_timeout_throws()
    {
        var opts = new WebServiceManagerOptions
        {
            Operation = new OperationOptions { StateTransitionTimeoutSeconds = 0, MaxRetries = 1 }
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => opts.Validate());
    }

    [Fact]
    public void Negative_max_retries_throws()
    {
        var opts = new WebServiceManagerOptions
        {
            Operation = new OperationOptions { StateTransitionTimeoutSeconds = 5, MaxRetries = -1 }
        };
        Assert.Throws<ArgumentOutOfRangeException>(() => opts.Validate());
    }

    [Fact]
    public void Zero_retries_is_allowed()
    {
        var opts = new WebServiceManagerOptions
        {
            Operation = new OperationOptions { StateTransitionTimeoutSeconds = 5, MaxRetries = 0 }
        };
        opts.Validate();
    }

    [Fact]
    public void HealthCheck_Timeout_converts_seconds_to_timespan()
    {
        var opts = new HealthCheckOptions { TimeoutSeconds = 7 };
        Assert.Equal(TimeSpan.FromSeconds(7), opts.Timeout);
    }

    [Fact]
    public void Operation_StateTransitionTimeout_converts_seconds_to_timespan()
    {
        var opts = new OperationOptions { StateTransitionTimeoutSeconds = 12, MaxRetries = 1 };
        Assert.Equal(TimeSpan.FromSeconds(12), opts.StateTransitionTimeout);
    }
}

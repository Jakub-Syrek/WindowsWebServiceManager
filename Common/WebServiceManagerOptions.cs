namespace WindowsWebServiceManager.Common;

using System;
using System.Collections.Generic;
using WindowsWebServiceManager.Models;

/// <summary>
/// Root options bound from appsettings.json "WebServiceManager" section.
/// </summary>
public sealed class WebServiceManagerOptions
{
    public HealthCheckOptions HealthCheck { get; set; } = new();
    public OperationOptions Operation { get; set; } = new();
    public bool IisAutoDiscovery { get; set; } = true;
    public List<WebAppDescriptor> Applications { get; set; } = new();
    public ServiceAccountOptions ServiceAccount { get; set; } = new();

    public void Validate()
    {
        HealthCheck.Validate();
        Operation.Validate();
    }
}

public sealed class HealthCheckOptions
{
    public int TimeoutSeconds { get; set; } = 5;

    public void Validate()
    {
        if (TimeoutSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(TimeoutSeconds), "TimeoutSeconds must be positive.");
    }

    public TimeSpan Timeout => TimeSpan.FromSeconds(TimeoutSeconds);
}

public sealed class OperationOptions
{
    public int StateTransitionTimeoutSeconds { get; set; } = 30;
    public int MaxRetries { get; set; } = 3;

    public void Validate()
    {
        if (StateTransitionTimeoutSeconds <= 0)
            throw new ArgumentOutOfRangeException(nameof(StateTransitionTimeoutSeconds));
        if (MaxRetries < 0)
            throw new ArgumentOutOfRangeException(nameof(MaxRetries));
    }

    public TimeSpan StateTransitionTimeout => TimeSpan.FromSeconds(StateTransitionTimeoutSeconds);
}

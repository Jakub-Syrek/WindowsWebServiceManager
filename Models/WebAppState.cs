namespace WindowsWebServiceManager.Models;

using System;

/// <summary>
/// Snapshot of a web application's current runtime state.
/// </summary>
public sealed record WebAppState(
    WebAppDescriptor Descriptor,
    WebAppStatus Status,
    int? ProcessId,
    DateTime? StartTime,
    bool? HealthHttpOk,
    int? HealthHttpStatus,
    string? Detail);

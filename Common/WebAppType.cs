namespace WindowsWebServiceManager.Common;

/// <summary>
/// Supported hosting models for managed web applications.
/// </summary>
public enum WebAppType
{
    Iis,
    Kestrel,
    WindowsService,
    Docker
}

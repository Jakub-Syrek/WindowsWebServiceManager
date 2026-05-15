namespace WindowsWebServiceManager.Models;

public enum WebAppStatus
{
    Unknown,
    Stopped,
    Starting,
    Running,
    Stopping,
    Unhealthy,
    NotFound
}

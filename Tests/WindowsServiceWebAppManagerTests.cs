namespace WindowsWebServiceManager.Tests;

using System.ServiceProcess;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services.Managers;
using Xunit;

public class WindowsServiceWebAppManagerTests
{
    [Theory]
    [InlineData(ServiceControllerStatus.Running, WebAppStatus.Running)]
    [InlineData(ServiceControllerStatus.Stopped, WebAppStatus.Stopped)]
    [InlineData(ServiceControllerStatus.StartPending, WebAppStatus.Starting)]
    [InlineData(ServiceControllerStatus.StopPending, WebAppStatus.Stopping)]
    [InlineData(ServiceControllerStatus.ContinuePending, WebAppStatus.Starting)]
    [InlineData(ServiceControllerStatus.PausePending, WebAppStatus.Stopping)]
    [InlineData(ServiceControllerStatus.Paused, WebAppStatus.Stopped)]
    public void MapStatus_translates_service_controller_status(ServiceControllerStatus s, WebAppStatus expected)
    {
        Assert.Equal(expected, WindowsServiceWebAppManager.MapStatus(s));
    }
}

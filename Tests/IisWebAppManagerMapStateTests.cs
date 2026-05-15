namespace WindowsWebServiceManager.Tests;

using Microsoft.Web.Administration;
using WindowsWebServiceManager.Models;
using WindowsWebServiceManager.Services.Managers;
using Xunit;

public class IisWebAppManagerMapStateTests
{
    [Theory]
    [InlineData(ObjectState.Started, WebAppStatus.Running)]
    [InlineData(ObjectState.Starting, WebAppStatus.Starting)]
    [InlineData(ObjectState.Stopped, WebAppStatus.Stopped)]
    [InlineData(ObjectState.Stopping, WebAppStatus.Stopping)]
    [InlineData(ObjectState.Unknown, WebAppStatus.Unknown)]
    public void MapState_translates_iis_object_state(ObjectState s, WebAppStatus expected)
    {
        Assert.Equal(expected, IisWebAppManager.MapState(s));
    }
}

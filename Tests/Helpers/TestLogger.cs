namespace WindowsWebServiceManager.Tests.Helpers;

using Microsoft.Extensions.Logging.Abstractions;

internal static class TestLogger
{
    public static Microsoft.Extensions.Logging.ILogger<T> For<T>() => NullLogger<T>.Instance;
}

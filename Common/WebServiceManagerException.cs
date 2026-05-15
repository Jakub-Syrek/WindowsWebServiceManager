namespace WindowsWebServiceManager.Common;

using System;

public class WebServiceManagerException : Exception
{
    public WebServiceManagerException(string message) : base(message) { }
    public WebServiceManagerException(string message, Exception inner) : base(message, inner) { }
}

public sealed class WebAppNotFoundException : WebServiceManagerException
{
    public string AppId { get; }

    public WebAppNotFoundException(string appId)
        : base($"Web application '{appId}' was not found in the registry.")
    {
        AppId = appId;
    }
}

public sealed class UnsupportedOperationException : WebServiceManagerException
{
    public UnsupportedOperationException(string message) : base(message) { }
}

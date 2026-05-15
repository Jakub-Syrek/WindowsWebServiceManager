namespace WindowsWebServiceManager.Tests.Helpers;

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NSubstitute;

/// <summary>
/// HttpMessageHandler that records every request and returns a scripted response
/// (or whatever the response factory produces). Used to test code that takes
/// <see cref="IHttpClientFactory"/> without spinning up a real HTTP server.
/// </summary>
public sealed class StubHttpMessageHandler : HttpMessageHandler
{
    private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
    public List<HttpRequestMessage> Requests { get; } = new();

    public StubHttpMessageHandler(HttpStatusCode status, string? body = null)
        : this(_ => new HttpResponseMessage(status) { Content = body == null ? null : new StringContent(body) })
    {
    }

    public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        _responder = responder;
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Add(request);
        return Task.FromResult(_responder(request));
    }

    public static IHttpClientFactory AsFactory(StubHttpMessageHandler handler)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>())
            .Returns(_ => new HttpClient(handler, disposeHandler: false));
        return factory;
    }
}

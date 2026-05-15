using System;
using System.Net;
using System.Text;
using System.Threading;

// Tiny long-running HTTP server used by KestrelProcessManager E2E tests.
// Usage: wwsm-testtarget --port 5099 [--unhealthy]
//   /health             -> 200 OK ("ok"), or 503 when --unhealthy
//   /admin/cache/clear  -> 200 OK (POST or GET)
//   /shutdown           -> exits process (also responds to Ctrl+C and CloseMainWindow)

int port = 0;
bool unhealthy = false;
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--port" && i + 1 < args.Length)
        port = int.Parse(args[++i]);
    else if (args[i] == "--unhealthy")
        unhealthy = true;
}

if (port == 0)
{
    Console.Error.WriteLine("--port <number> is required");
    return 2;
}

using var listener = new HttpListener();
listener.Prefixes.Add($"http://localhost:{port}/");
listener.Start();
Console.WriteLine($"listening on http://localhost:{port}/");

var exiting = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; exiting.Cancel(); };

while (!exiting.IsCancellationRequested)
{
    HttpListenerContext ctx;
    try { ctx = await listener.GetContextAsync().WaitAsync(exiting.Token); }
    catch (OperationCanceledException) { break; }

    var path = ctx.Request.Url?.AbsolutePath ?? "/";
    var resp = ctx.Response;

    switch (path)
    {
        case "/health":
            resp.StatusCode = unhealthy ? 503 : 200;
            Write(resp, unhealthy ? "unhealthy" : "ok");
            break;
        case "/admin/cache/clear":
            resp.StatusCode = 200;
            Write(resp, "cache cleared");
            break;
        case "/shutdown":
            resp.StatusCode = 200;
            Write(resp, "bye");
            exiting.Cancel();
            break;
        default:
            resp.StatusCode = 404;
            Write(resp, "not found");
            break;
    }
}

listener.Stop();
return 0;

static void Write(HttpListenerResponse resp, string body)
{
    var bytes = Encoding.UTF8.GetBytes(body);
    resp.ContentLength64 = bytes.Length;
    resp.OutputStream.Write(bytes, 0, bytes.Length);
    resp.Close();
}

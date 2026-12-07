using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace FlowBloxTest.Services;

internal sealed class WebClickTestServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new(TimeSpan.FromSeconds(30));
    private readonly ConcurrentBag<Task> _connections = [];
    private readonly Task _serving;
    public ConcurrentQueue<(string Method, string Path)> Requests { get; } = [];
    public string BaseUrl { get; }

    public WebClickTestServer()
    {
        _listener.Start();
        BaseUrl = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}";
        _serving = ServeAsync();
    }

    private async Task ServeAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var client = await _listener.AcceptTcpClientAsync(_stop.Token);
                _connections.Add(RespondAsync(client));
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
    }

    private async Task RespondAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                var line = await reader.ReadLineAsync(_stop.Token);
                if (line == null)
                    return; // Chrome can close a speculative connection without sending a request.

                var request = line.Split(' ');
                var contentLength = 0;
                while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync(_stop.Token)))
                {
                    if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        contentLength = int.Parse(line[15..].Trim());
                }

                if (contentLength > 0)
                    await reader.ReadBlockAsync(new char[contentLength], _stop.Token);

                Requests.Enqueue((request[0], request[1]));
                var body = Encoding.UTF8.GetBytes(RenderPage(request[1]));
                var header = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(header, _stop.Token);
                await stream.WriteAsync(body, _stop.Token);
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested)
            {
            }
            catch (IOException) when (_stop.IsCancellationRequested)
            {
            }
            catch (IOException exception) when (exception.InnerException is SocketException socket &&
                (socket.SocketErrorCode == SocketError.ConnectionReset || socket.SocketErrorCode == SocketError.ConnectionAborted))
            {
                // Browser shutdown can reset speculative connections and outstanding favicon requests.
            }
        }
    }

    private static string RenderPage(string path)
    {
        var body = path switch
        {
            "/login" => """
                <form action="/session" method="post">
                <input id="username" name="username" autocomplete="username">
                <input id="password" name="password" type="password" autocomplete="current-password">
                <button id="login" type="submit">Log in</button></form>
                """,
            "/session" => """
                <h1>Signed in</h1><output id="result">idle</output>
                <button id="change" onclick="result.textContent='changed:'+ ++window.actions">Change DOM</button>
                <button id="delayed" onclick="window.actions++;setTimeout(()=>result.textContent='delayed:'+window.actions,150)">Delayed change</button>
                <a id="navigate" href="/destination">Navigate</a>
                <form action="/submission" method="post"><button id="submit">Submit once</button></form>
                <script>window.actions=0;</script>
                """,
            "/destination" => "<h1 id=\"navigation-complete\">New document</h1>",
            "/submission" => "<h1 id=\"submission-complete\">Submitted once</h1>",
            _ => string.Empty
        };
        return "<!doctype html><html lang=\"en\"><head><title>Click fixture</title></head><body>" + body + "</body></html>";
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        _serving.GetAwaiter().GetResult();
        Task.WhenAll(_connections).GetAwaiter().GetResult();
        _stop.Dispose();
    }
}

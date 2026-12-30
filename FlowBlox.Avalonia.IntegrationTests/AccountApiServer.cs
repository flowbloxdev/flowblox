using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Synthetic loopback account endpoint; no production account, email or credentials are used.
/// </summary>
internal sealed class AccountApiServer : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Task _loop;
    private readonly string _captcha;

    public AccountApiServer(string captcha)
    {
        _captcha = captcha;
        _listener.Start();
        Endpoint = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
        _loop = ServeAsync(_cancellation.Token);
    }

    public string Endpoint { get; }
    public JArray Extensions { get; set; } = new();
    public ConcurrentDictionary<string, JObject> Requests { get; } = new();
    public ConcurrentDictionary<string, string> Targets { get; } = new();
    public ConcurrentQueue<(string Route, JObject Body)> History { get; } = new();

    private async Task ServeAsync(CancellationToken cancellation)
    {
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(cancellation);
                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
                var request = (await reader.ReadLineAsync(cancellation)).Split(' ');
                var contentLength = 0;
                string header;
                while (!string.IsNullOrEmpty(header = await reader.ReadLineAsync(cancellation)))
                {
                    if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        contentLength = int.Parse(header[15..].Trim());
                }
                var buffer = new char[contentLength];
                if (contentLength > 0)
                    await reader.ReadBlockAsync(buffer.AsMemory(), cancellation);
                var body = contentLength > 0 ? JObject.Parse(new string(buffer)) : new JObject();
                var route = request[1].Split('?')[0].Trim('/');
                Requests[request[0] + " " + route] = body;
                History.Enqueue((request[0] + " " + route, body));
                Targets[route] = request[1];
                var response = BuildResponse(route, request[0], body).ToString(Newtonsoft.Json.Formatting.None);
                var bytes = Encoding.UTF8.GetBytes(response);
                var responseHeader = Encoding.ASCII.GetBytes(
                    $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(responseHeader, cancellation);
                await stream.WriteAsync(bytes, cancellation);
            }
        }
        catch (Exception exception) when (exception is OperationCanceledException or ObjectDisposedException or SocketException)
        {
            if (!cancellation.IsCancellationRequested)
                throw;
        }
    }

    private JToken BuildResponse(string route, string method, JObject body) => route switch
    {
        "apimetadata.php" => new JObject
        {
            ["ApiName"] = "Synthetic account API",
            ["Capabilities"] = new JObject { ["CanLogin"] = true, ["CanRegister"] = true, ["CanRequestPasswordReset"] = true }
        },
        "extensions.php" => Extensions,
        "version_content.php" => new JObject { ["HasContent"] = true },
        "captcha.php" => new JObject { ["CaptchaId"] = "synthetic-captcha", ["CaptchaImage"] = "data:image/png;base64," + _captcha },
        "login.php" => new JObject { ["Token"] = "synthetic-token" },
        "project_version.php" => new JObject { ["VersionNumber"] = 7 },
        "project.php" => method == "POST"
            ? new JObject { ["ProjectGuid"] = "00000000-0000-0000-0000-000000000123" }
            : new JObject
            {
                ["Guid"] = "00000000-0000-0000-0000-000000000123",
                ["Name"] = "Synthetic remote project",
                ["Description"] = "Synthetic remote description",
                ["Visibility"] = "Public",
                ["Classification"] = "Function"
            },
        "projects.php" => new JArray(new JObject
        {
            ["Guid"] = "00000000-0000-0000-0000-000000000123",
            ["Name"] = "Synthetic Project",
            ["Description"] = "Synthetic catalog description",
            ["Visibility"] = "Public",
            ["Classification"] = "Function",
            ["CreatedBy"] = 1,
            ["Versions"] = new JArray(new JObject { ["VersionNumber"] = 7, ["Comment"] = "Synthetic stable version" })
        }),
        "userinfo.php" => method == "PUT" ? body : new JObject
        {
            ["FirstName"] = "Ada", ["LastName"] = "Example", ["UserName"] = "synthetic", ["Email"] = "synthetic@example.test"
        },
        _ => new JObject()
    };

    public async ValueTask DisposeAsync()
    {
        _cancellation.Cancel();
        _listener.Stop();
        await _loop;
        _cancellation.Dispose();
    }
}

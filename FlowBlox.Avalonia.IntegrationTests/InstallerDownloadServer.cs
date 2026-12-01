using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed class InstallerDownloadServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _cancellation = new();
    private TaskCompletionSource _releaseDownload;

    public InstallerDownloadServer()
    {
        _listener.Start();
        InstallerUrl = "http://127.0.0.1:" + ((IPEndPoint)_listener.LocalEndpoint).Port + "/FlowBlox.msi";
        ResetDownload();
        _ = ServeAsync();
    }

    public string InstallerUrl { get; }

    public bool ReturnEmpty { get; set; }

    public bool HoldDownload { get; set; }

    public int DownloadCount { get; private set; }

    public TaskCompletionSource DownloadRequested { get; private set; }

    public void ResetDownload()
    {
        DownloadRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _releaseDownload = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    public void ReleaseDownload()
    {
        _releaseDownload.TrySetResult();
    }

    public void Dispose()
    {
        _cancellation.Cancel();
        _listener.Stop();
        _cancellation.Dispose();
    }

    private async Task ServeAsync()
    {
        var cancellation = _cancellation.Token;
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                using var client = await _listener.AcceptTcpClientAsync(cancellation);
                using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                while (!string.IsNullOrEmpty(await reader.ReadLineAsync(cancellation)))
                {
                }

                DownloadCount++;
                DownloadRequested.TrySetResult();
                if (HoldDownload)
                    await _releaseDownload.Task.WaitAsync(cancellation);

                byte[] content = ReturnEmpty ? [] : [1, 2, 3, 4];
                var header = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Length: "
                    + content.Length + "\r\nConnection: close\r\n\r\n");
                await stream.WriteAsync(header, cancellation);
                await stream.WriteAsync(content, cancellation);
            }
        }
        catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
        {
            if (!cancellation.IsCancellationRequested)
                throw;
        }
    }
}

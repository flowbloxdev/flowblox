using System.IO.Pipes;
using System.Text.Json;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Runtime;

namespace FlowBlox.Core.Models.FlowBlocks.AI;

/// <summary>
/// Coordinates model loads over one ExecuteProject parent-child edge, including acknowledgements from ancestors.
/// </summary>
internal sealed class OnnxModelLoadChannel : IDisposable
{
    private readonly BaseRuntime _runtime;
    private readonly NamedPipeServerStream _pipe;
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<int> _childProcess = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Task _listener;

    internal string PipeName { get; } = "FlowBlox.Onnx." + Guid.NewGuid().ToString("N");

    internal OnnxModelLoadChannel(BaseRuntime runtime)
    {
        _runtime = runtime;
        _pipe = new NamedPipeServerStream(
            PipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        _listener = Task.Run(ListenAsync);
    }

    internal void BindChildProcess(int processId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(processId);
        _childProcess.SetResult(processId);
    }

    internal static async Task RequestAsync(
        string pipeName,
        int loadingProcessId,
        string modelFolder,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(timeout.Token).ConfigureAwait(false);
        using var writer = new StreamWriter(pipe, leaveOpen: true) { AutoFlush = true };
        using var reader = new StreamReader(pipe, leaveOpen: true);
        var request = new OnnxModelLoadRequest
        {
            SenderProcessId = Environment.ProcessId,
            LoadingProcessId = loadingProcessId,
            ModelFolder = modelFolder
        };
        await writer.WriteLineAsync(JsonSerializer.Serialize(request).AsMemory(), timeout.Token).ConfigureAwait(false);
        var response = await reader.ReadLineAsync(timeout.Token).ConfigureAwait(false);
        if (response != "released")
            throw new IOException("An ancestor did not acknowledge the ONNX model load request.");
    }

    public void Dispose()
    {
        _stop.Cancel();
        _pipe.Dispose();
        _listener.GetAwaiter().GetResult();
        _stop.Dispose();
    }

    private async Task ListenAsync()
    {
        try
        {
            var childProcessId = await _childProcess.Task.WaitAsync(_stop.Token).ConfigureAwait(false);
            while (!_stop.IsCancellationRequested)
            {
                await _pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                using var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, _runtime.GetCancellationToken());
                requestTimeout.CancelAfter(TimeSpan.FromSeconds(30));
                using var reader = new StreamReader(_pipe, leaveOpen: true);
                using var writer = new StreamWriter(_pipe, leaveOpen: true) { AutoFlush = true };
                try
                {
                    var message = await reader.ReadLineAsync(requestTimeout.Token).ConfigureAwait(false);
                    var request = message == null ? null : JsonSerializer.Deserialize<OnnxModelLoadRequest>(message);
                    if (request == null
                        || request.SenderProcessId != childProcessId
                        || request.LoadingProcessId <= 0
                        || request.LoadingProcessId == Environment.ProcessId
                        || string.IsNullOrWhiteSpace(request.ModelFolder))
                    {
                        await writer.WriteLineAsync("rejected".AsMemory(), requestTimeout.Token).ConfigureAwait(false);
                        continue;
                    }

                    FlowBloxRuntimeModelCoordinator.ReleaseForDescendant(
                        _runtime,
                        request.LoadingProcessId,
                        request.ModelFolder,
                        requestTimeout.Token);
                    await FlowBloxRuntimeModelCoordinator.NotifyAncestorsAsync(
                        _runtime,
                        request.LoadingProcessId,
                        request.ModelFolder,
                        requestTimeout.Token).ConfigureAwait(false);
                    await writer.WriteLineAsync("released".AsMemory(), requestTimeout.Token).ConfigureAwait(false);
                }
                catch (Exception exception) when (exception is IOException or OperationCanceledException or JsonException)
                {
                    if (!_stop.IsCancellationRequested)
                        _runtime.Report("ONNX model load coordination with a child RunnerHost failed.", FlowBloxLogLevel.Warning, exception);
                }
                finally
                {
                    if (!_stop.IsCancellationRequested && _pipe.IsConnected)
                        _pipe.Disconnect();
                }
            }
        }
        catch (Exception exception) when (_stop.IsCancellationRequested && exception is OperationCanceledException or ObjectDisposedException or IOException)
        {
        }
        catch (Exception exception)
        {
            _runtime.Report("ONNX model load listener failed.", FlowBloxLogLevel.Warning, exception);
        }
    }
}

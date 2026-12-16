using System.IO.Pipes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Runtime;

namespace FlowBlox.Core.Util.LocalAI.Master;

/// <summary>
/// Root-owned request server. Local and child requests pass through the same serial gate.
/// </summary>
internal sealed class OnnxMasterServer : IDisposable
{
    private readonly BaseRuntime _runtime;
    private readonly IOnnxInferenceBackend _backend;
    private readonly OnnxModelRegistry _models;
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly List<Task> _requests = [];
    private readonly Task _listener;

    internal string Endpoint { get; } = "FlowBlox.Onnx.Master." + Guid.NewGuid().ToString("N");
    internal string AccessToken { get; } = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    internal OnnxMasterServer(BaseRuntime runtime, int maximum, IOnnxInferenceBackend? backend = null)
    {
        _runtime = runtime;
        _backend = backend ?? new OnnxInferenceBackend(runtime);
        _models = new OnnxModelRegistry(maximum, _backend);
        _listener = Task.Run(ListenAsync);
    }

    private async Task ListenAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                var pipe = new NamedPipeServerStream(
                    Endpoint,
                    PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                try
                {
                    await pipe.WaitForConnectionAsync(_stop.Token).ConfigureAwait(false);
                }
                catch
                {
                    pipe.Dispose();
                    throw;
                }
                var work = Task.Run(() => ServeSafelyAsync(pipe));
                lock (_requests)
                {
                    _requests.RemoveAll(request => request.IsCompletedSuccessfully);
                    _requests.Add(work);
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
        }
    }

    private async Task ServeSafelyAsync(NamedPipeServerStream pipe)
    {
        try
        {
            await ServeAsync(pipe).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is IOException or ObjectDisposedException or OperationCanceledException)
        {
            _runtime.Report("ONNX master client connection ended during request cleanup: " + exception.Message);
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe)
    {
        using (pipe)
        using (var cancellation = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token, _runtime.GetCancellationToken()))
        {
            string requestId = string.Empty;
            var entered = false;
            Task? monitor = null;
            try
            {
                using var admission = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
                admission.CancelAfter(TimeSpan.FromSeconds(30));
                var envelope = await OnnxPipeProtocol.ReadAsync<OnnxWireRequest>(pipe, admission.Token).ConfigureAwait(false);
                if (envelope.Version != 1 || envelope.AccessToken != AccessToken || envelope.ClientProcessId <= 0)
                    throw new UnauthorizedAccessException("ONNX master request registration is invalid.");
                var request = envelope.Request;
                requestId = request.RequestId;
                if (string.IsNullOrWhiteSpace(requestId) || !Enum.IsDefined(request.ModelKind) || !Enum.IsDefined(request.Operation))
                    throw new InvalidDataException("Invalid ONNX request identity or operation.");
                monitor = MonitorCancellationAsync(pipe, cancellation);
                await _gate.WaitAsync(cancellation.Token).ConfigureAwait(false);
                entered = true;

                // Current flows are sequential. Before enabling multithreaded access, use active-model
                // leases and per-session gates; DirectML permits only one active Run per session.
                // This gate runs independently of the root TaskRunner, which may be waiting on a child.
                var context = new OnnxInferenceContext(cancellation.Token, (message, level) =>
                {
                    var qualified = $"[ONNX request={requestId} client={envelope.ClientProcessId} source={request.Source}] {message}";
                    OnnxPipeProtocol.WriteAsync(pipe, new OnnxWireMessage
                    {
                        Kind = "Log", RequestId = requestId, Message = qualified, Level = level
                    }, cancellation.Token).GetAwaiter().GetResult();
                    if (envelope.ClientProcessId != Environment.ProcessId)
                        _runtime.Report(qualified, level);
                });
                context.Report($"ONNX master pid={Environment.ProcessId}: Accepted operation={request.Operation} kind={request.ModelKind}");
                var model = _models.Get(request, context);
                var result = request.Operation == OnnxOperation.Load
                    ? new OnnxInferenceResult()
                    : _backend.Execute(model.Model, request, context);
                cancellation.Token.ThrowIfCancellationRequested();
                result.ModelInstanceId = model.InstanceId;
                result.MasterProcessId = Environment.ProcessId;
                context.Report($"ONNX master pid={Environment.ProcessId}: Completed operation={request.Operation} instance={model.InstanceId}");
                await OnnxPipeProtocol.WriteAsync(pipe, new OnnxWireMessage
                {
                    Kind = "Result", RequestId = requestId, Result = result
                }, cancellation.Token).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                var cancelled = exception is OperationCanceledException || cancellation.IsCancellationRequested;
                try
                {
                    using var responseTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    await OnnxPipeProtocol.WriteAsync(pipe, new OnnxWireMessage
                    {
                        Kind = cancelled ? "Cancelled" : "Error",
                        RequestId = requestId,
                        Message = exception.Message,
                        ExceptionType = exception.GetType().FullName,
                        ExceptionDetails = exception.ToString(),
                        IsSetupFailure = exception is OnnxModelSetupException
                    }, responseTimeout.Token).ConfigureAwait(false);
                }
                catch (Exception sendError) when (sendError is IOException or OperationCanceledException)
                {
                    // A disconnected client has no recipient; native state is cleaned up before reuse.
                }
            }
            finally
            {
                if (entered)
                    _gate.Release();
                cancellation.Cancel();
                if (monitor != null)
                    await monitor.ConfigureAwait(false);
            }
        }
    }

    private static async Task MonitorCancellationAsync(Stream stream, CancellationTokenSource cancellation)
    {
        try
        {
            await stream.ReadAsync(new byte[1], cancellation.Token).ConfigureAwait(false);
            cancellation.Cancel();
        }
        catch (Exception exception) when (exception is OperationCanceledException or IOException or ObjectDisposedException)
        {
            cancellation.Cancel();
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        try
        {
            _listener.GetAwaiter().GetResult();
            Task[] pending;
            lock (_requests)
                pending = _requests.ToArray();
            Task.WhenAll(pending).GetAwaiter().GetResult();
        }
        finally
        {
            try
            {
                _models.CloseAll(message => _runtime.Report(message));
                _runtime.Report($"ONNX master pid={Environment.ProcessId}: Shutdown completed; all retained models released.");
            }
            finally
            {
                _gate.Dispose();
                _stop.Dispose();
            }
        }
    }
}

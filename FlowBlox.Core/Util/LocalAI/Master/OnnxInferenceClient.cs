using System.IO.Pipes;
using System.Runtime.CompilerServices;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Components.Knowledge.PassageReduction;
using FlowBlox.Core.Models.Components.Knowledge.VectorStores;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util;

namespace FlowBlox.Core.Util.LocalAI.Master;

/// <summary>
/// The single ONNX access layer for root and descendant runtimes. Only the root owns a server.
/// </summary>
internal static class OnnxInferenceClient
{
    private static readonly ConditionalWeakTable<BaseRuntime, OnnxMasterConnection> Connections = new();
    private static readonly object ConnectionGate = new();

    internal static bool ShouldHandleOperationFailure(Exception exception) =>
        exception is not OperationCanceledException and not ExecutionEnvironmentPrerequisiteException;

    internal static void Attach(BaseRuntime runtime, string? endpoint, string? accessToken)
    {
        if (string.IsNullOrWhiteSpace(endpoint) && string.IsNullOrWhiteSpace(accessToken))
            return;
        if (string.IsNullOrWhiteSpace(endpoint) || string.IsNullOrWhiteSpace(accessToken))
            throw new InvalidDataException("The root ONNX master endpoint and registration must both be provided.");
        lock (ConnectionGate)
        {
            if (Connections.TryGetValue(runtime, out _))
                throw new InvalidOperationException("The runtime already has an ONNX master connection.");
            Connections.Add(runtime, new OnnxMasterConnection { Endpoint = endpoint, AccessToken = accessToken });
        }
    }

    internal static OnnxMasterConnection GetConnection(BaseRuntime runtime, IOnnxInferenceBackend? backend = null)
    {
        lock (ConnectionGate)
        {
            if (Connections.TryGetValue(runtime, out var existing))
                return existing;
            var configured = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxMaxResidentModels)?.Value;
            var maximum = int.TryParse(configured, out var value) && value >= 0
                ? value
                : FlowBloxOptions.DefaultOnnxMaxResidentModels;
            var server = new OnnxMasterServer(runtime, maximum, backend);
            var connection = new OnnxMasterConnection
            {
                Endpoint = server.Endpoint,
                AccessToken = server.AccessToken,
                OwnedServer = server
            };
            Connections.Add(runtime, connection);
            runtime.Report($"ONNX master pid={Environment.ProcessId}: Started for root runtime; maximum resident models={maximum}.");
            return connection;
        }
    }

    internal static OnnxInferenceResult Invoke(BaseRuntime runtime, OnnxInferenceRequest request, PassageReducer? reducer = null)
    {
        OnnxAvailability.EnsureAvailable();
        EnsureProviderConfigured(request.ModelKind);
        request.ModelFolder = Path.GetFullPath(request.ModelFolder);
        return InvokeAsync(GetConnection(runtime), runtime, request, runtime.GetCancellationToken(), reducer).GetAwaiter().GetResult();
    }

    internal static void EnsureProviderConfigured(OnnxModelKind modelKind)
    {
        if (OnnxExecutionProviderSettings.Configured == null)
        {
            throw new ExecutionEnvironmentPrerequisiteException(
                "ONNX execution provider", GetSetupTarget(modelKind), OptionsConstants.AIOnnxProvider,
                new InvalidOperationException(Util.Resources.FlowBloxResourceUtil.GetLocalizedString("OnnxProvider_NotConfigured", typeof(FlowBloxTexts))));
        }
    }

    internal static void Preload(BaseRuntime runtime, BaseFlowBlock block, OnnxInferenceRequest request, Enum setupNotification)
    {
        if (string.IsNullOrWhiteSpace(request.ModelFolder))
            throw new InvalidOperationException($"ONNX {request.ModelKind} initialization failed: ModelFolder is null or empty.");

        var modelFolder = Path.GetFullPath(request.ModelFolder);
        try
        {
            if (!Directory.Exists(modelFolder))
                throw new ExecutionEnvironmentPrerequisiteException("ONNX " + request.ModelKind, GetSetupTarget(request.ModelKind), modelFolder);

            Invoke(runtime, request);
        }
        catch (ExecutionEnvironmentPrerequisiteException failure)
        {
            block.CreateNotification(runtime, setupNotification, failure);
            throw;
        }
    }

    internal static async Task<OnnxInferenceResult> InvokeAsync(
        OnnxMasterConnection connection,
        BaseRuntime runtime,
        OnnxInferenceRequest request,
        CancellationToken cancellationToken,
        PassageReducer? reducer = null)
    {
        using var pipe = new NamedPipeClientStream(".", connection.Endpoint, PipeDirection.InOut, PipeOptions.Asynchronous);
        using var admission = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        admission.CancelAfter(TimeSpan.FromSeconds(30));
        await pipe.ConnectAsync(admission.Token).ConfigureAwait(false);
        request.ReduceContextOnClient = reducer != null;
        request.AllowOverlappingPassageScores = reducer?.AllowsOverlappingScores == true;
        var envelope = new OnnxWireRequest { AccessToken = connection.AccessToken, Request = request };
        await OnnxPipeProtocol.WriteAsync(pipe, envelope, admission.Token).ConfigureAwait(false);

        using var registration = cancellationToken.Register(() => pipe.Dispose());
        while (true)
        {
            OnnxWireMessage message;
            
            try
            {
                message = await OnnxPipeProtocol.ReadAsync<OnnxWireMessage>(pipe, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (cancellationToken.IsCancellationRequested && exception is IOException or ObjectDisposedException)
            {
                throw new OperationCanceledException("The ONNX request was cancelled.", exception, cancellationToken);
            }

            if (message.RequestId != request.RequestId && message.Kind != "Error")
                throw new InvalidDataException("The ONNX master response belongs to another request.");

            switch (message.Kind)
            {
                case "Log":
                    runtime.Report(message.Message, message.Level);
                    break;
                case "ReductionReady" when reducer != null:
                    await ReduceContextAsync(pipe, runtime, request, reducer, cancellationToken).ConfigureAwait(false);
                    break;
                case "Result":
                    cancellationToken.ThrowIfCancellationRequested();
                    return message.Result ?? throw new InvalidDataException("Missing ONNX result.");
                case "Cancelled":
                case "Error":
                    throw CreateRequestException(message, request, cancellationToken);
                default:
                    throw new InvalidDataException("Unknown ONNX master message.");
            }
        }
    }

    private static async Task ReduceContextAsync(
        Stream pipe,
        BaseRuntime runtime,
        OnnxInferenceRequest request,
        PassageReducer reducer,
        CancellationToken token)
    {
        var configuration = new ContextSelectionConfiguration
        {
            Text = request.Text,
            TargetCharacters = request.Selection.TargetCharacters,
            SourceSeparator = request.Selection.SourceSeparator,
            SourceHeaderLines = request.Selection.SourceHeaderLines
        };
        configuration.PassageScoreRequested += (_, args) =>
        {
            token.ThrowIfCancellationRequested();
            args.Score = RequestPassageScoreAsync(pipe, runtime, request, args.Passage, token).GetAwaiter().GetResult();
        };

        using var registry = runtime.BeginRegistryScope();
        var reduced = reducer.Reduce(configuration, runtime);
        await OnnxPipeProtocol.WriteAsync(pipe, new OnnxWireMessage
        {
            Kind = "ReducedContext",
            RequestId = request.RequestId,
            Message = reduced
        }, token).ConfigureAwait(false);
    }

    private static async Task<double?> RequestPassageScoreAsync(
        Stream pipe,
        BaseRuntime runtime,
        OnnxInferenceRequest request,
        string passage,
        CancellationToken token)
    {
        try
        {
            await OnnxPipeProtocol.WriteAsync(pipe, new OnnxWireMessage
            {
                Kind = "ScorePassage",
                RequestId = request.RequestId,
                Message = passage
            }, token).ConfigureAwait(false);

            while (true)
            {
                var message = await OnnxPipeProtocol.ReadAsync<OnnxWireMessage>(pipe, token).ConfigureAwait(false);
                if (message.Kind is "Cancelled" or "Error")
                    throw CreateRequestException(message, request, token);
                if (message.RequestId != request.RequestId)
                    throw new InvalidDataException("The ONNX passage score response belongs to another request.");

                if (message.Kind == "PassageScore")
                    return message.Score;
                if (message.Kind != "Log")
                    throw new InvalidDataException("Invalid ONNX passage score response.");

                runtime.Report(message.Message, message.Level);
            }
        }
        catch (Exception exception) when (token.IsCancellationRequested && exception is IOException or ObjectDisposedException)
        {
            throw new OperationCanceledException("The ONNX passage score request was cancelled.", exception, token);
        }
    }

    private static Exception CreateRequestException(OnnxWireMessage message, OnnxInferenceRequest request, CancellationToken token)
    {
        if (message.Kind == "Cancelled")
            return new OperationCanceledException(message.Message, token);

        var failure = new OnnxRemoteException(message.Message, message.ExceptionType, message.ExceptionDetails);
        return message.IsSetupFailure
            ? new ExecutionEnvironmentPrerequisiteException("ONNX " + request.ModelKind, GetSetupTarget(request.ModelKind), request.ModelFolder, failure)
            : failure;
    }

    private static Type GetSetupTarget(OnnxModelKind kind) =>
        kind == OnnxModelKind.Embedding ? typeof(VectorStore) : typeof(OnnxModelFlowBlock);

    internal static void Finish(BaseRuntime runtime)
    {
        OnnxMasterConnection? connection;
        lock (ConnectionGate)
        {
            if (!Connections.TryGetValue(runtime, out connection))
                return;
            Connections.Remove(runtime);
        }
        connection.OwnedServer?.Dispose();
    }
}

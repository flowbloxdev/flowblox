namespace FlowBlox.Core.Util.LocalAI.Master;

/// <summary>
/// Owns resident native models; callers hold the master's single execution gate.
/// </summary>
internal sealed class OnnxModelRegistry : IDisposable
{
    private readonly int _maximum;
    private readonly IOnnxInferenceBackend _backend;
    private readonly List<OnnxModelEntry> _models = [];

    internal OnnxModelRegistry(int maximum, IOnnxInferenceBackend backend)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maximum);
        _maximum = maximum;
        _backend = backend;
    }

    internal OnnxModelEntry Get(
        OnnxInferenceRequest request,
        OnnxInferenceContext context,
        string? knownKey = null)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        string key;
        try
        {
            key = knownKey ?? OnnxModelIdentity.CreateKey(request);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new OnnxModelSetupException(exception);
        }
        var existing = _models.FirstOrDefault(model => model.Key == key);
        if (existing != null)
        {
            _models.Remove(existing);
            _models.Add(existing);
            if (knownKey == null)
                context.Report($"ONNX master pid={Environment.ProcessId}: Reused model instance={existing.InstanceId} kind={request.ModelKind} folder={request.ModelFolder}");
            return existing;
        }

        while (_maximum > 0 && _models.Count >= _maximum)
        {
            var previous = _models[0];
            previous.Model.Dispose();
            _models.RemoveAt(0);
            context.Report($"ONNX master pid={Environment.ProcessId}: Evicted model instance={previous.InstanceId} kind={previous.Kind} at capacity={_maximum}");
        }

        context.Report($"ONNX master pid={Environment.ProcessId}: Loading model kind={request.ModelKind} folder={request.ModelFolder}");
        IDisposable resource;
        try
        {
            resource = _backend.CreateModel(request, context);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new OnnxModelSetupException(exception);
        }
        var entry = new OnnxModelEntry
        {
            Key = key,
            Folder = request.ModelFolder,
            Kind = request.ModelKind,
            Model = resource
        };
        _models.Add(entry);
        context.Report($"ONNX master pid={Environment.ProcessId}: Loaded model instance={entry.InstanceId} kind={request.ModelKind} resident={_models.Count}");
        return entry;
    }

    internal void CloseAll(Action<string> report)
    {
        List<Exception> failures = [];
        foreach (var entry in _models.ToArray())
        {
            try
            {
                entry.Model.Dispose();
                report($"ONNX master pid={Environment.ProcessId}: Closed model instance={entry.InstanceId} kind={entry.Kind}");
            }
            catch (Exception exception)
            {
                failures.Add(exception);
            }
        }
        _models.Clear();
        if (failures.Count > 0)
            throw new AggregateException("Closing retained ONNX models failed.", failures);
    }

    public void Dispose() => CloseAll(_ => { });
}

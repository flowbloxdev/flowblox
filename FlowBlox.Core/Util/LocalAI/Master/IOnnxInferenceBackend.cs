namespace FlowBlox.Core.Util.LocalAI.Master;

internal interface IOnnxInferenceBackend
{
    IDisposable CreateModel(OnnxInferenceRequest request, OnnxInferenceContext context);
    OnnxInferenceResult Execute(IDisposable model, OnnxInferenceRequest request, OnnxInferenceContext context);

    Func<string, double?> CreatePassageScorer(IDisposable model, OnnxInferenceRequest request, CancellationToken token) =>
        throw new NotSupportedException("The inference backend does not support scoring context passages.");
}

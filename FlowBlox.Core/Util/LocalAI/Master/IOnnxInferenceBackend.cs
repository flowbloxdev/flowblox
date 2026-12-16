namespace FlowBlox.Core.Util.LocalAI.Master;

internal interface IOnnxInferenceBackend
{
    IDisposable CreateModel(OnnxInferenceRequest request, OnnxInferenceContext context);
    OnnxInferenceResult Execute(IDisposable model, OnnxInferenceRequest request, OnnxInferenceContext context);
}

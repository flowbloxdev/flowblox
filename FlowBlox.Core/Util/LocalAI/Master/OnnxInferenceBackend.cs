using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Knowledge.ContextSelection;
using FlowBlox.Core.Util.Knowledge.Embeddings;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxInferenceBackend : IOnnxInferenceBackend
{
    private readonly BaseRuntime _runtime;

    internal OnnxInferenceBackend(BaseRuntime runtime) => _runtime = runtime;

    public Func<string, double?> CreatePassageScorer(IDisposable model, OnnxInferenceRequest request, CancellationToken token) =>
        ((OnnxContextSelector)model).CreatePassageScorer(
            request.Prompt,
            request.Selection.ContextWindowTokens,
            token,
            request.AllowOverlappingPassageScores);

    public IDisposable CreateModel(OnnxInferenceRequest request, OnnxInferenceContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        FlowBloxOnnxRuntimeLoader.Instance.EnsureLoaded(request.Provider, _runtime, message => context.Report(message));
        if (request.ModelKind == OnnxModelKind.GenAI)
            FlowBloxOnnxRuntimeGenAiLoader.Instance.EnsureLoaded(request.Provider, _runtime, message => context.Report(message));
        return request.ModelKind switch
        {
            OnnxModelKind.GenAI => new OnnxGenerationModel(request.ModelFolder, request.Provider),
            OnnxModelKind.QuestionAnswering => new OnnxQuestionAnsweringModel(request.ModelFolder, request.Provider),
            OnnxModelKind.Embedding => new OnnxEmbeddingModel(request.ModelFolder, request.Provider),
            OnnxModelKind.ContextSelection => new OnnxContextSelector(request.ModelFolder, request.Provider),
            OnnxModelKind.TextClassification => new OnnxTextClassifier(request.ModelFolder, request.Provider),
            _ => throw new InvalidDataException("Unsupported ONNX model kind.")
        };
    }

    public OnnxInferenceResult Execute(IDisposable model, OnnxInferenceRequest request, OnnxInferenceContext context)
    {
        context.CancellationToken.ThrowIfCancellationRequested();
        switch (request.Operation)
        {
            case OnnxOperation.Generate:
                return new OnnxInferenceResult { Text = ((OnnxGenerationModel)model).Generate(request, context) };
            case OnnxOperation.Answer:
                return new OnnxInferenceResult
                {
                    Text = ((OnnxQuestionAnsweringModel)model).Answer(request.Prompt, request.Text, request.QuestionAnswering, context.CancellationToken)
                };
            case OnnxOperation.EmbeddingProfile:
                return new OnnxInferenceResult { Text = ((OnnxEmbeddingModel)model).Profile };
            case OnnxOperation.SplitText:
                return new OnnxInferenceResult
                {
                    Texts = ((OnnxEmbeddingModel)model).SplitText(request.Text, request.ChunkSize, request.ChunkOverlap).ToArray()
                };
            case OnnxOperation.Embed:
                var vectors = new List<float[]>();
                foreach (var text in request.Texts)
                {
                    context.CancellationToken.ThrowIfCancellationRequested();
                    vectors.Add(((OnnxEmbeddingModel)model).Embed(text, context.CancellationToken));
                }
                return new OnnxInferenceResult { Vectors = vectors.ToArray() };
            case OnnxOperation.SelectContext:
                return new OnnxInferenceResult
                {
                    Selection = ((OnnxContextSelector)model).Select(request.Text, request.Prompt, request.Selection, context)
                };
            case OnnxOperation.Classify:
                return new OnnxInferenceResult
                {
                    Text = ((OnnxTextClassifier)model).Classify(
                        request.Text,
                        OnnxTextClassifier.ParseCategories(request.Categories),
                        request.MaximumTokens,
                        context.CancellationToken)
                };
            default:
                throw new InvalidDataException("Unsupported ONNX inference operation.");
        }
    }
}

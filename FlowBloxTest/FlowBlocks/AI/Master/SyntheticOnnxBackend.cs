using FlowBlox.Core.Util.Knowledge.ContextSelection;
using FlowBlox.Core.Util.LocalAI.Master;

namespace FlowBloxTest.FlowBlocks.AI.Master;

internal sealed class SyntheticOnnxBackend : IOnnxInferenceBackend
{
    internal List<SyntheticOnnxModel> Models { get; } = [];
    internal bool FailLoading { get; set; }
    internal Action<OnnxInferenceContext>? BeforeExecute { get; set; }
    internal int ExecuteCount { get; private set; }
    internal List<string> ScoredPassages { get; } = [];

    public Func<string, double?> CreatePassageScorer(IDisposable model, OnnxInferenceRequest request, CancellationToken token) =>
        passage =>
        {
            token.ThrowIfCancellationRequested();
            ScoredPassages.Add(passage);
            return passage == "unscorable" ? null : 0.75;
        };

    public IDisposable CreateModel(OnnxInferenceRequest request, OnnxInferenceContext context)
    {
        if (FailLoading)
            throw new InvalidDataException("Synthetic package is incomplete.");
        var model = new SyntheticOnnxModel();
        Models.Add(model);
        return model;
    }

    public OnnxInferenceResult Execute(IDisposable model, OnnxInferenceRequest request, OnnxInferenceContext context)
    {
        BeforeExecute?.Invoke(context);
        context.CancellationToken.ThrowIfCancellationRequested();
        ExecuteCount++;
        context.Report("Synthetic prefill completed.");
        if (request.Prompt == "fail")
            throw new InvalidOperationException("Synthetic inference failed.", new IOException("Synthetic inner diagnostic."));
        return new OnnxInferenceResult
        {
            Text = request.Prompt,
            Texts = request.Texts,
            Vectors = [[1f, 2f, 3f]],
            Selection = new ContextSelectionResult
            {
                Text = request.Text,
                CandidateCount = 7,
                EvaluatedWindowCount = 5,
                PassingCandidateCount = 3
            }
        };
    }
}

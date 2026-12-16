using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal sealed class OnnxInferenceContext
{
    private readonly Action<string, FlowBloxLogLevel> _report;

    internal OnnxInferenceContext(CancellationToken cancellationToken, Action<string, FlowBloxLogLevel> report)
    {
        CancellationToken = cancellationToken;
        _report = report;
    }

    internal CancellationToken CancellationToken { get; }

    internal void Report(string message, FlowBloxLogLevel level = FlowBloxLogLevel.Info) => _report(message, level);
}

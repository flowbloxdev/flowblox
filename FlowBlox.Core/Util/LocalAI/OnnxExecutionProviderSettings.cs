using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Resolves the application's single ONNX provider setting, falling back to CPU for invalid values.
/// Native runtimes retain their provider until the application is restarted.
/// </summary>
public static class OnnxExecutionProviderSettings
{
    public static AiExecutionProviders Current
    {
        get
        {
            var value = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxProvider)?.Value?.Trim();
            return Parse(value);
        }
    }

    internal static AiExecutionProviders Parse(string value) =>
        Enum.TryParse<AiExecutionProviders>(value?.Trim(), true, out var provider) && Enum.IsDefined(provider)
            ? provider
            : AiExecutionProviders.Default;
}

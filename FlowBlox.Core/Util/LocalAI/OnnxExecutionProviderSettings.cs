using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.AI;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Resolves the application's ONNX provider setting and accepts the legacy name for CPU.
/// Native runtimes retain their provider until the application is restarted.
/// </summary>
public static class OnnxExecutionProviderSettings
{
    public static AiExecutionProviders Current
    {
        get => Configured ?? AiExecutionProviders.CPU;
    }

    public static AiExecutionProviders? Configured =>
        TryParse(FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxProvider)?.Value, out var provider)
            ? provider
            : null;

    internal static bool TryParse(string? value, out AiExecutionProviders provider)
    {
        var name = value?.Trim();
        if (string.Equals(name, "Default", StringComparison.OrdinalIgnoreCase))
            name = nameof(AiExecutionProviders.CPU);

        return Enum.TryParse(name, ignoreCase: true, out provider)
            && Enum.IsDefined(provider)
            && string.Equals(provider.ToString(), name, StringComparison.OrdinalIgnoreCase);
    }
}

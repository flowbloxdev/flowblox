using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

public sealed class GenerationTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(GenerationTexts));
}

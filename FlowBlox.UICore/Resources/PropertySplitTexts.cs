using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

/// <summary>
/// Resolves the original split-list transaction messages.
/// </summary>
public sealed class PropertySplitTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(PropertySplitTexts));
}

using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

/// <summary>
/// Resolves existing generated-grid operation labels.
/// </summary>
public sealed class PropertyCollectionTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(PropertyCollectionTexts));
}

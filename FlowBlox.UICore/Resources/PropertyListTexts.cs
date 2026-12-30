using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

/// <summary>
/// Resolves the shared collection empty state.
/// </summary>
public sealed class PropertyListTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(PropertyListTexts));
}

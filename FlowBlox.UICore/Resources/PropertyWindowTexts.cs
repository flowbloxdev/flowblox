using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

/// <summary>
/// Resolves the original property window's commit actions.
/// </summary>
public sealed class PropertyWindowTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(PropertyWindowTexts));
}

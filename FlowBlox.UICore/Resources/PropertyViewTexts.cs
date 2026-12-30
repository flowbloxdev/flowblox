using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

/// <summary>
/// Resolves the original property form validation and error messages.
/// </summary>
public sealed class PropertyViewTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(PropertyViewTexts));
}

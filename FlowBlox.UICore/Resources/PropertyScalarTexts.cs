using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

/// <summary>
/// Resolves scalar field-selection and toggle labels from their original resources.
/// </summary>
public sealed class PropertyScalarTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(PropertyScalarTexts));
}

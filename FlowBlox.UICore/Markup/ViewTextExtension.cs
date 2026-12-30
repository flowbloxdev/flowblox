using Avalonia.Markup.Xaml;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Avalonia.Markup;

public sealed class ViewTextExtension(Type resourceType, string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        FlowBloxResourceUtil.GetLocalizedString(key, resourceType);
}

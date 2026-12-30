using Avalonia.Markup.Xaml;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Markup;

public sealed class OptionTextExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => OptionsTexts.Get(key);
}

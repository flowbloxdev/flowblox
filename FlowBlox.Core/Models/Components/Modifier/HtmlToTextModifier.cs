using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Util.Markup;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;

namespace FlowBlox.Core.Models.Components.Modifier;

[Display(Name = "HtmlToTextModifier_DisplayName", Description = "HtmlToTextModifier_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class HtmlToTextModifier : ModifierBase
{
    [Display(Name = "HtmlToTextModifier_ContentType", Description = "HtmlToTextModifier_ContentType_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    public string? ContentType { get; set; }

    [Display(Name = "HtmlToTextModifier_NonHtmlBehavior", Description = "HtmlToTextModifier_NonHtmlBehavior_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    public NonHtmlBehavior NonHtmlBehavior { get; set; } = NonHtmlBehavior.KeepOriginal;

    public override string Modify(BaseRuntime runtime, string value) => HtmlTextExtractor.Extract(
        value,
        this.Resolve(modifier => modifier.NonHtmlBehavior),
        this.Resolve(modifier => modifier.ContentType));

    public override string ToString() =>
        FlowBloxResourceUtil.GetLocalizedString("HtmlToTextModifier_DisplayName", typeof(FlowBloxTexts));
}

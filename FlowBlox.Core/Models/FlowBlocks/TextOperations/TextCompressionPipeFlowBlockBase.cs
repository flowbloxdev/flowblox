using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Components.Text;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.TextOperations;

public abstract class TextCompressionPipeFlowBlockBase : BasePipeFlowBlock
{
    [Required]
    [Display(Name = "TextCompressionPipeFlowBlockBase_Strategy", Description = "TextCompressionPipeFlowBlockBase_Strategy_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [FlowBloxAssociation]
    [FlowBloxItemsSource(Method = nameof(GetPossibleStrategies), DisplayMember = nameof(TextCompressionStrategyBase.Name))]
    public TextCompressionStrategyBase Strategy { get; set; }

    public IEnumerable<TextCompressionStrategyBase> GetPossibleStrategies()
    {
        return FlowBloxRegistryProvider.GetRegistry().GetManagedObjects<TextCompressionStrategyBase>();
    }

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 16, SKColors.SteelBlue);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_box_minus_outline, 32, SKColors.SteelBlue);

    public override FlowBlockCategory GetCategory()
    {
        return FlowBlockCategory.TextOperations;
    }

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(Strategy));
        return properties;
    }

    public override List<Type> NotificationTypes
    {
        get
        {
            var types = base.NotificationTypes;
            types.Add(typeof(TextCompressionNotifications));
            return types;
        }
    }

    protected abstract TextCompressionNotifications FailureNotification { get; }

    protected abstract string Transform(string text, CancellationToken cancellationToken);

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            var text = InputField?.StringValue ?? string.Empty;
            string result;
            try
            {
                result = Transform(text, runtime.GetCancellationToken());
            }
            catch (Exception exception) when (exception is InvalidDataException or ArgumentException or OverflowException)
            {
                CreateNotification(runtime, FailureNotification, exception);
                GenerateResult(runtime);
                return;
            }

            runtime.Report($"Text transformation completed: {text.Length} -> {result.Length} characters.");
            GenerateResult(runtime, result);
        });
    }
}

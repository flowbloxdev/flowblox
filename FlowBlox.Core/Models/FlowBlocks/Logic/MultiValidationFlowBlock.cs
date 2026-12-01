using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.Core.Models.FlowBlocks.Logic;

[FlowBloxUIGroup("MultiValidationFlowBlock_Groups_Validations", 0)]
[Display(Name = "MultiValidationFlowBlock_DisplayName", Description = "MultiValidationFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class MultiValidationFlowBlock : BaseValidationFlowBlock
{
    [Display(Name = "MultiValidationFlowBlock_MessageHeader", Description = "MultiValidationFlowBlock_MessageHeader_Tooltip",
        ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxTextBox(MultiLine = true)]
    public string MessageHeader { get; set; } = "The following validation messages were generated:";

    [Display(Name = "MultiValidationFlowBlock_Separator", Description = "MultiValidationFlowBlock_Separator_Tooltip",
        ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [FlowBloxTextBox(MultiLine = true)]
    public string Separator { get; set; } = Environment.NewLine;

    [Required]
    [MinLength(1)]
    [Display(Name = "MultiValidationFlowBlock_Validations", Description = "MultiValidationFlowBlock_Validations_Tooltip",
        ResourceType = typeof(FlowBloxTexts), GroupName = "MultiValidationFlowBlock_Groups_Validations", Order = 0)]
    [FlowBloxListView(SplitMode = true, IsMovable = true, ColumnMemberNames = [nameof(ValidationRule.ValidationMessage)])]
    [FlowBloxCardList(DisplayPropertyNames = [nameof(ValidationRule.ValidationMessage)])]
    public ObservableCollection<ValidationRule> Validations { get; set; } = [];

    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(ValidationNotifications)];

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(Validations));
        return properties;
    }

    protected override string? GetValidationFailureMessage()
    {
        var messages = Validations
            .Where(validation => !validation.IsValid())
            .Select(validation => validation.ResolveMessage())
            .ToList();
        if (messages.Count == 0)
            return null;

        var details = string.Join(this.Resolve(block => block.Separator), messages);
        var header = this.Resolve(block => block.MessageHeader);
        return string.IsNullOrEmpty(header) ? details : header + Environment.NewLine + details;
    }

    protected override Enum GetValidationNotification(FlowBloxLogLevel logLevel) =>
        logLevel == FlowBloxLogLevel.Warning
            ? ValidationNotifications.ValidationWarning
            : ValidationNotifications.ValidationError;

    public enum ValidationNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Warning)]
        [Display(Name = "Validation failed")]
        ValidationWarning,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Validation failed")]
        ValidationError
    }
}

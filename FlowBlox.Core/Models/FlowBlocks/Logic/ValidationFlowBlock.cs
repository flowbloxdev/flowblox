using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.Core.Models.FlowBlocks.Logic;

[FlowBloxUIGroup("ValidationFlowBlock_Groups_Validation", 0)]
[Display(Name = "ValidationFlowBlock_DisplayName", Description = "ValidationFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class ValidationFlowBlock : BaseValidationFlowBlock
{
    [Required]
    [MinLength(1)]
    [Display(Name = "ValidationFlowBlock_Conditions", Description = "ValidationFlowBlock_Conditions_Tooltip",
        ResourceType = typeof(FlowBloxTexts), GroupName = "ValidationFlowBlock_Groups_Validation", Order = 0)]
    [FlowBloxDataGrid(IsMovable = true, ColumnMemberNames = [nameof(LogicalCondition.LogicalOperator), nameof(LogicalCondition.DisplayName)])]
    [FlowBloxAssociation(CreatableTypes = [typeof(FieldLogicalComparisonCondition), typeof(LogicalGroupCondition)])]
    public ObservableCollection<LogicalCondition> Conditions { get; set; } = [];

    [Required]
    [Display(Name = "ValidationFlowBlock_ValidationMessage", Description = "ValidationFlowBlock_ValidationMessage_Tooltip",
        ResourceType = typeof(FlowBloxTexts), GroupName = "ValidationFlowBlock_Groups_Validation", Order = 1)]
    [FlowBloxTextBox(MultiLine = true)]
    public string ValidationMessage { get; set; } = string.Empty;

    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(ValidationNotifications)];

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(Conditions));
        return properties;
    }

    protected override string? GetValidationFailureMessage()
    {
        return new LogicalGroupCondition { Conditions = Conditions }.Check()
            ? null
            : this.Resolve(block => block.ValidationMessage, required: true);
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

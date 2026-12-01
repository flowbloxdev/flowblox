using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.FlowBlocks.Additions;

namespace FlowBlox.Core.Models.FlowBlocks.Logic;

[Display(Name = "ValidationRule_DisplayName", ResourceType = typeof(FlowBloxTexts))]
public sealed class ValidationRule : FlowBloxReactiveObject
{
    [Required]
    [Display(Name = "ValidationRule_ValidationMessage", Description = "ValidationRule_ValidationMessage_Tooltip",
        ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxTextBox(MultiLine = true)]
    public string ValidationMessage { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    [Display(Name = "ValidationRule_Conditions", Description = "ValidationRule_Conditions_Tooltip",
        ResourceType = typeof(FlowBloxTexts), Order = 1)]
    [FlowBloxDataGrid(IsMovable = true, ColumnMemberNames = [nameof(LogicalCondition.LogicalOperator), nameof(LogicalCondition.DisplayName)])]
    [FlowBloxAssociation(CreatableTypes = [typeof(FieldLogicalComparisonCondition), typeof(LogicalGroupCondition)])]
    public ObservableCollection<LogicalCondition> Conditions { get; set; } = [];

    public bool IsValid() => new LogicalGroupCondition { Conditions = Conditions }.Check();

    public string ResolveMessage() => this.Resolve(rule => rule.ValidationMessage, required: true);

    public override string ToString() => ValidationMessage ?? string.Empty;
}

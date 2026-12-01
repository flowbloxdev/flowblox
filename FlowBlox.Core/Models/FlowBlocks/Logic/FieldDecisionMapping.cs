using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Logic
{
    [Display(Name = "FieldDecisionMapping_DisplayName", ResourceType = typeof(FlowBloxTexts))]
    public sealed class FieldDecisionMapping : FlowBloxReactiveObject
    {
        [Required]
        [Display(Name = "FieldDecisionMapping_Field", ResourceType = typeof(FlowBloxTexts), Order = 0)]
        [FlowBloxAssociation(Operations = UIOperations.Create | UIOperations.Edit | UIOperations.Delete)]
        public FieldElement Field { get; set; }

        [Display(Name = "DecisionFlowBlock_Decisions", Description = "DecisionFlowBlock_Decisions_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        [FlowBloxListView(
            ColumnMemberNames = new[]
            {
                nameof(FieldComparisonCondition.FieldElement),
                nameof(FieldComparisonCondition.Operator),
                nameof(FieldComparisonCondition.Value),
                nameof(FieldComparisonCondition.OutputValue)
            },
            IsMovable = true)]
        public ObservableCollection<FieldComparisonCondition> Decisions { get; set; } = [];

        [Display(Name = "DecisionFlowBlock_FallbackValue", Description = "DecisionFlowBlock_FallbackValue_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
        [FlowBloxTextBox(MultiLine = true)]
        public string FallbackValue { get; set; }

        public override string ToString() => Field?.Name ?? string.Empty;
    }
}

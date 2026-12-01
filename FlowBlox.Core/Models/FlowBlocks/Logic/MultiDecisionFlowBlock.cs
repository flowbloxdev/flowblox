using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Logic
{
    [FlowBloxUIGroup("DecisionFlowBlock_Groups_Decisions", 0)]
    [Display(Name = "MultiDecisionFlowBlock_DisplayName", Description = "MultiDecisionFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
    public sealed class MultiDecisionFlowBlock : BaseResultFlowBlock
    {
        [Display(Name = "MultiDecisionFlowBlock_MappingEntries", Description = "MultiDecisionFlowBlock_MappingEntries_Tooltip", ResourceType = typeof(FlowBloxTexts), GroupName = "DecisionFlowBlock_Groups_Decisions", Order = 0)]
        [FlowBloxListView(SplitMode = true, ColumnMemberNames = new[] { nameof(FieldDecisionMapping.Field) })]
        public ObservableCollection<FieldDecisionMapping> MappingEntries { get; set; } = [];

        public override List<FieldElement> Fields => MappingEntries
            .Select(mapping => mapping.Field)
            .Where(outputField => outputField != null)
            .ToList();

        public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.source_branch, 16, SKColors.Goldenrod);
        public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.source_branch, 32, SKColors.Goldenrod);

        public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;

        public override FlowBlockCategory GetCategory() => FlowBlockCategory.Logic;

        public override List<string> GetDisplayableProperties()
        {
            var properties = base.GetDisplayableProperties();
            properties.Add(nameof(MappingEntries));
            return properties;
        }

        public override bool Execute(BaseRuntime runtime, object data)
        {
            return Invoke(runtime, data, () =>
            {
                var values = new Dictionary<FieldElement, string>();
                foreach (var mapping in MappingEntries)
                    values.Add(mapping.Field, ResolveValue(mapping));

                GenerateResult(runtime, [values]);
            });
        }

        private static string ResolveValue(FieldDecisionMapping mapping)
        {
            foreach (var decision in mapping.Decisions)
            {
                if (!decision.Compare())
                    continue;

                return string.IsNullOrEmpty(decision.OutputValue)
                    ? decision.FieldElement?.StringValue
                    : decision.Resolve(owner => owner.OutputValue);
            }

            return string.IsNullOrEmpty(mapping.FallbackValue)
                ? null
                : mapping.Resolve(owner => owner.FallbackValue);
        }
    }
}

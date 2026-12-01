using FlowBlox.Core.Models.FlowBlocks.Additions;

using FlowBlox.Core.Util.Resources;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.Base.DatasetSelection
{
    public static class FlowBlockDatasetSelectorFactory
    {
        public static FlowBlockDatasetSelectorBase Create(
            Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>> passedResults,
            IList<InputBehaviorAssignment> inputBehaviorAssignments)
        {
            if (passedResults == null)
                throw new ArgumentNullException(nameof(passedResults));

            if (inputBehaviorAssignments == null)
                throw new ArgumentNullException(nameof(inputBehaviorAssignments));

            inputBehaviorAssignments = inputBehaviorAssignments
                .Where(assignment => assignment?.FlowBlock != null)
                .ToList();

            var behaviors = inputBehaviorAssignments
                .Select(a => a.Behavior)
                .Distinct()
                .ToList();

            if (!AreCompatible(inputBehaviorAssignments))
            {
                throw new InvalidOperationException(
                    "Cross/CrossValid, RowWise/RowWiseValid and Sequential must not be mixed. First/Last variants may be attached to any mode.");
            }

            if (behaviors.Contains(InputBehavior.Sequential))
                return new FlowBlockSequentialDatasetSelector(passedResults, inputBehaviorAssignments);

            bool usesRowWise = behaviors.Contains(InputBehavior.RowWise) ||
                               behaviors.Contains(InputBehavior.RowWiseValid);

            if (usesRowWise)
                return new FlowBlockRowWiseDatasetSelector(passedResults, inputBehaviorAssignments);

            // Default: "normal" combination selector (Cross + First/Last/etc.)
            return new FlowBlockCombinationDatasetSelector(passedResults, inputBehaviorAssignments);
        }

        public static ValidationResult ValidateInputBehaviors(
            IEnumerable<InputBehaviorAssignment> assignments,
            ValidationContext context)
        {
            if (AreCompatible(assignments))
                return ValidationResult.Success;

            return new ValidationResult(
                FlowBloxResourceUtil.GetLocalizedString("InputBehaviorAssignment_IncompatibleModes"),
                [context.MemberName]);
        }

        private static bool AreCompatible(IEnumerable<InputBehaviorAssignment> assignments)
        {
            var behaviors = (assignments ?? [])
                .Where(assignment => assignment?.FlowBlock != null)
                .Select(assignment => assignment.Behavior)
                .ToHashSet();
            var modes = 0;
            if (behaviors.Contains(InputBehavior.Cross) || behaviors.Contains(InputBehavior.CrossValid))
                modes++;
            if (behaviors.Contains(InputBehavior.RowWise) || behaviors.Contains(InputBehavior.RowWiseValid))
                modes++;
            if (behaviors.Contains(InputBehavior.Sequential))
                modes++;
            return modes <= 1;
        }
    }
}

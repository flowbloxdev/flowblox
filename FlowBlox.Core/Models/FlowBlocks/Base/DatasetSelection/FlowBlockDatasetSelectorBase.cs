using FlowBlox.Core.Models.FlowBlocks.Additions;

namespace FlowBlox.Core.Models.FlowBlocks.Base.DatasetSelection
{
    public abstract class FlowBlockDatasetSelectorBase
    {
        protected readonly Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>> passedResults;
        protected readonly IList<InputBehaviorAssignment> inputBehaviorAssignments;

        public FlowBlockDatasetSelectorBase(
             Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>> passedResults,
             IList<InputBehaviorAssignment> inputBehaviorAssignments)
        {
            this.passedResults = passedResults ?? throw new ArgumentNullException(nameof(passedResults));
            ArgumentNullException.ThrowIfNull(inputBehaviorAssignments);
            this.inputBehaviorAssignments = inputBehaviorAssignments.Where(assignment => assignment?.FlowBlock != null).ToList();
        }

        public abstract List<FlowBlockOutDataset> GetResults();

        protected FlowBlockOutDataset SelectSingleDataset(
            List<FlowBlockOutDataset> datasets,
            InputBehavior behavior)
        {
            if (datasets.Count == 0)
                return null;

            return behavior switch
            {
                InputBehavior.First => datasets.First(),
                InputBehavior.Last => datasets.Last(),
                InputBehavior.FirstValid => datasets.FirstOrDefault(IsValid) ?? datasets.First(),
                InputBehavior.LastValid => datasets.LastOrDefault(IsValid) ?? datasets.First(),
                _ => throw new InvalidOperationException($"Unsupported single-value input behavior '{behavior}'.")
            };
        }

        protected bool IsValid(FlowBlockOutDataset item)
        {
            return item?.FieldValueMappings != null &&
                   item.FieldValueMappings.Any(x => !string.IsNullOrEmpty(x.Value));
        }

        protected InputBehaviorAssignment GetInputBehaviorAssignment(BaseResultFlowBlock underlyingFlowBlock)
        {
            return inputBehaviorAssignments.Single(y => y.FlowBlock == underlyingFlowBlock);
        }
    }
}

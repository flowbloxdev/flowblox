using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;

namespace FlowBlox.Core.Models.FlowBlocks.Base.DatasetSelection
{
    /// <summary>
    /// Appends input rows in assignment order and clears fields of inactive inputs.
    /// Shared ancestor values remain attached to the active row.
    /// </summary>
    public sealed class FlowBlockSequentialDatasetSelector : FlowBlockDatasetSelectorBase
    {
        public FlowBlockSequentialDatasetSelector(
            Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>> passedResults,
            IList<InputBehaviorAssignment> inputBehaviorAssignments)
            : base(passedResults, inputBehaviorAssignments)
        {
        }

        public override List<FlowBlockOutDataset> GetResults()
        {
            var inputs = inputBehaviorAssignments
                .Select(assignment => assignment.FlowBlock)
                .Distinct()
                .ToList();
            var rows = inputs.ToDictionary(input => input, GetRows);
            var inputFields = inputs.ToDictionary(
                input => input,
                input => GetFields(input, rows[input]));
            var allFields = inputFields.Values.SelectMany(fields => fields).Distinct().ToList();
            var streams = inputBehaviorAssignments
                .Where(assignment => assignment.Behavior == InputBehavior.Sequential)
                .Select(assignment => assignment.FlowBlock)
                .ToList();
            var constants = inputBehaviorAssignments
                .Where(assignment => assignment.Behavior != InputBehavior.Sequential)
                .ToList();
            var constantMappings = constants
                .Select(assignment => SelectSingleDataset(rows[assignment.FlowBlock], assignment.Behavior))
                .Where(dataset => dataset != null)
                .SelectMany(dataset => dataset.FieldValueMappings ?? [])
                .ToList();
            var constantFields = constants.SelectMany(assignment => inputFields[assignment.FlowBlock]).ToHashSet();
            var results = new List<FlowBlockOutDataset>();

            foreach (var input in streams)
            {
                var inactiveFields = allFields.Except(inputFields[input]).Except(constantFields).ToHashSet();

                foreach (var row in rows[input])
                {
                    var mappings = new List<FlowBlockOutDatasetFieldValueMapping>();
                    var activeMappings = (row.FieldValueMappings ?? []).Concat(constantMappings).ToList();

                    foreach (var mapping in activeMappings)
                    {
                        var preceding = new Dictionary<FieldElement, string>(mapping.PrecedingFieldValues ?? []);
                        foreach (var inactiveField in inactiveFields)
                            preceding.Remove(inactiveField);

                        mappings.Add(new FlowBlockOutDatasetFieldValueMapping
                        {
                            Field = mapping.Field,
                            Value = mapping.Value,
                            PrecedingFieldValues = preceding
                        });
                    }

                    var populatedFields = activeMappings.Select(mapping => mapping.Field).ToHashSet();
                    foreach (var field in allFields.Where(field => !populatedFields.Contains(field)))
                    {
                        mappings.Add(new FlowBlockOutDatasetFieldValueMapping
                        {
                            Field = field,
                            Value = null,
                            PrecedingFieldValues = []
                        });
                    }

                    results.Add(new FlowBlockOutDataset { FieldValueMappings = mappings });
                }
            }

            return results;
        }

        private List<FlowBlockOutDataset> GetRows(BaseFlowBlock input)
        {
            if (!passedResults.TryGetValue(input, out var outputs))
                return [];

            return outputs
                .SelectMany(output => output.Results ?? [])
                .ToList();
        }

        private static List<FieldElement> GetFields(
            BaseFlowBlock input,
            List<FlowBlockOutDataset> rows)
        {
            var declaredFields = input is BaseResultFlowBlock resultBlock
                ? resultBlock.Fields
                : [];

            return declaredFields
                .Concat(rows.SelectMany(row => row.FieldValueMappings ?? []).Select(mapping => mapping.Field))
                .Where(field => field != null)
                .Distinct()
                .ToList();
        }
    }
}

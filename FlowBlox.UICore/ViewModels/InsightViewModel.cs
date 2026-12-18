using FlowBlox.Core.Models.Components;
﻿using FlowBlox.Core.Models.FlowBlocks.Additions;
using System.Collections.ObjectModel;

namespace FlowBlox.UICore.ViewModels
{
    public class InsightViewModel
    {
        public ObservableCollection<FlowBlockOutDataset> FlowBlockOutDatasets { get; set; }
        public FlowBlockOutDataset CurrentDataset { get; private set; }
        public IReadOnlyList<FieldElement> ColumnFields { get; }
        public int CurrentDatasetIndex => FlowBlockOutDatasets.IndexOf(CurrentDataset);

        public InsightViewModel(List<FlowBlockOutDataset> flowBlockOutDatasets, FlowBlockOutDataset currentDataset)
        {
            FlowBlockOutDatasets = new ObservableCollection<FlowBlockOutDataset>(flowBlockOutDatasets);
            CurrentDataset = currentDataset;
            ColumnFields = FlowBlockOutDatasets
                .SelectMany(dataset => dataset.FieldValueMappings ?? [])
                .Select(mapping => mapping.Field)
                .Distinct<FieldElement>(ReferenceEqualityComparer.Instance)
                .ToList();
        }
    }
}

using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.UICore.Converters;
using FlowBlox.UICore.ViewModels;
using InsightTexts = FlowBlox.UICore.Resources.InsightWindow;
using MahApps.Metro.Controls;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace FlowBlox.UICore.Views
{
    /// <summary>
    /// Interaktionslogik für InsightWindow.xaml
    /// </summary>
    public partial class InsightWindow : MetroWindow
    {
        public InsightWindow(
            List<FlowBlockOutDataset> flowBlockOutDatasets,
            FlowBlockOutDataset currentDataset,
            bool isInput)
        {
            InitializeComponent();
            Title = isInput ? InsightTexts.Input_Title : InsightTexts.Output_Title;
            DescriptionTextBlock.Text = isInput ? InsightTexts.Input_Description : InsightTexts.Output_Description;
            var viewModel = new InsightViewModel(flowBlockOutDatasets, currentDataset);
            DataContext = viewModel;
            InitializeDatasetColumns(viewModel);
        }

        private void InitializeDatasetColumns(InsightViewModel viewModel)
        {
            var duplicateNames = viewModel.ColumnFields
                .GroupBy(field => field.Name, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Skip(1).Any())
                .Select(group => group.Key)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            var converter = new FlowBlockOutDatasetToValueConverter();
            foreach (var field in viewModel.ColumnFields)
            {
                dataGrid.Columns.Add(new DataGridTextColumn
                {
                    Header = duplicateNames.Contains(field.Name) ? field.FullyQualifiedName : field.Name,
                    Binding = new Binding
                    {
                        Path = new PropertyPath("."),
                        Converter = converter,
                        ConverterParameter = field
                    },
                    Width = 200
                });
            }
        }
    }
}

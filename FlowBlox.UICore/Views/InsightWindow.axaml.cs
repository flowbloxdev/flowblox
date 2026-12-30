using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class InsightWindow : Window
{
    public InsightWindow()
    {
        InitializeComponent();
    }

    public InsightWindow(List<FlowBlockOutDataset> datasets, FlowBlockOutDataset current) : this()
    {
        ViewModel = new InsightViewModel(datasets, current);
        DataContext = ViewModel;
        ResultsGrid.Columns.Add(new DataGridTemplateColumn
        {
            Header = FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString(
                "DataGrid_Column_Status", typeof(Shared.Resources.InsightTexts)),
            Width = new DataGridLength(100),
            CellTemplate = new FuncDataTemplate<FlowBlockOutDataset>((dataset, _) =>
                ActionImage.Create(GetStatusIcon(dataset), 16))
        });
        foreach (var name in ViewModel.ColumnNames ?? [])
        {
            ResultsGrid.Columns.Add(new DataGridTextColumn
            {
                Header = name,
                Width = new DataGridLength(200),
                Binding = new Binding(".")
                {
                    Converter = new FuncValueConverter<FlowBlockOutDataset, string?>(dataset =>
                        dataset?.FieldValueMappings.FirstOrDefault(mapping => mapping.Field.Name == name)?.Value?
                            .Replace("\r\n", " ").Replace("\n", " "))
                }
            });
        }
    }

    public InsightViewModel ViewModel { get; private set; } = null!;

    private string GetStatusIcon(FlowBlockOutDataset? dataset)
    {
        var index = ViewModel.FlowBlockOutDatasets.IndexOf(dataset!);
        if (index < ViewModel.CurrentDatasetIndex)
            return "FlowBlox.Image.Apply";
        return index == ViewModel.CurrentDatasetIndex ? "FlowBlox.Image.Settings" : "FlowBlox.Image.Clock";
    }
}

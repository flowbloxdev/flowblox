using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Converters;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.Views;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.ViewModels;

/// <summary>
/// Keeps WPF columns and dialog ownership outside the shared test definition model.
/// </summary>
public sealed class TestDefinitionViewModel : TestDefinitionViewModelBase
{
    public TestDefinitionViewModel() : base(Dispatch)
    {
    }

    public Window OwnerWindow { get; set; }
    public ObservableCollection<DataGridColumn> TestResultsColumns { get; private set; } = new();

    private static void Dispatch(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null)
            action();
        else
            dispatcher.BeginInvoke(action, DispatcherPriority.DataBind);
    }

    protected override void UpdateTestResultsColumns()
    {
        TestResultsColumns = new ObservableCollection<DataGridColumn>(TestResultsColumnNames.Select(name =>
            new DataGridTextColumn
            {
                Header = name,
                Binding = new Binding(".")
                {
                    Converter = new FlowBlockOutDatasetToValueConverter(),
                    ConverterParameter = name
                },
                IsReadOnly = true,
                Width = 200
            }));
        OnPropertyChanged(nameof(TestResultsColumns));
    }

    protected override Task ShowExecutionErrorAsync(string message) =>
        MessageBoxHelper.ShowMessageBoxAsync(OwnerWindow as MetroWindow, MessageBoxType.Error, message);

    protected override Task<bool> EditConfigurationAsync(FlowBloxFieldTestConfiguration configuration)
    {
        var view = new Views.PropertyWindow(new PropertyWindowArgs(configuration))
        {
            Owner = OwnerWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return Task.FromResult(view.ShowDialog() == true);
    }

    protected override Task<string> EditInputAsync(string content)
    {
        var view = new EditContentView(content, enableFieldSelection: true)
        {
            Owner = OwnerWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return Task.FromResult(view.ShowDialog() == true ? view.ContentText : null);
    }

    protected override Task<FlowBlockOutDatasetFieldValueMapping> SelectOutputFieldAsync(FlowBlockOutDataset dataset)
    {
        var view = new MultiValueSelectionDialog(
            FlowBloxResourceUtil.GetLocalizedString("Title", typeof(Resources.FieldSelectionWindow)),
            string.Empty,
            new GenericSelectionHandler<FlowBlockOutDatasetFieldValueMapping>(dataset.FieldValueMappings, item => item.Field.Name))
        {
            Owner = OwnerWindow,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return Task.FromResult(view.ShowDialog() == true ? view.SelectedItem?.Value as FlowBlockOutDatasetFieldValueMapping : null);
    }

    protected override void OpenText(string text, string subject) => FlowBloxEditingHelper.OpenUsingEditor(text, subject);
}

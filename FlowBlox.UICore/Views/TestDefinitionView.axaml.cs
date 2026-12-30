using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Media;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Manager;
using FlowBlox.UICore.Shared.Resources;
using NativeModel = FlowBlox.UICore.Avalonia.ViewModels.TestDefinitionViewModel;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class TestDefinitionView : Window
{
    private readonly BaseFlowBlock? _requestedFlowBlock;
    private readonly bool _readOnly;
    private readonly FlowBloxTransactionEventHandler _transaction;

    public TestDefinitionView(FlowBloxTestDefinition definition, BaseFlowBlock? currentFlowBlock, bool readOnly = false)
    {
        _requestedFlowBlock = currentFlowBlock;
        _readOnly = readOnly;
        InitializeComponent();
        BuildColumnHeaders();
        ConfigureExpectationColumns();
        Datasets.ItemTemplate = new FuncDataTemplate<FlowBlockTestDataset>((entry, _) => BuildDatasetRow(entry!));
        ConfigureLogColumns();
        PopulateHelp(TestHelpItems, "Expander_TestCaseHelp_Note", 4);
        GeneratorHelpItems.Children.Add(new TextBlock { Text = Text("Expander_GeneratorHints_Text"), TextWrapping = TextWrapping.Wrap });
        PopulateHelp(GeneratorHelpItems, "Expander_GeneratorHints_Note", 5);
        _transaction = new FlowBloxTransactionEventHandler(
            definition,
            readOnly: readOnly,
            workingCopyOpened: InitializeWorkingCopy,
            canCommit: () => ViewModel.CanApply && !_readOnly,
            completed: result => Close(result));
        _transaction.Open();
    }

    public NativeModel ViewModel { get; private set; } = null!;
    public PropertyWindowCommitStatus CommitStatus => _transaction.CommitStatus;

    private void InitializeWorkingCopy(object workingCopy)
    {
        ReleaseModel();
        var definition = (FlowBloxTestDefinition)workingCopy;
        new FlowBloxTestDefinitionSynchronizer().Synchronize(definition, _requestedFlowBlock);
        var current = _requestedFlowBlock ?? new FlowBloxTestDefinitionLatestFlowBlockResolver().ResolveLatestFlowBlock(definition);
        ViewModel = new NativeModel(this, _readOnly)
        {
            HasExplicitFlowBlockContext = _requestedFlowBlock != null,
            TestDefinition = definition,
            CurrentFlowBlock = current
        };
        ViewModel.AcceptChanges("Native test definition view initialized");
        ViewModel.PropertyChanged += ModelChanged;
        ViewModel.RuntimeLogs.CollectionChanged += LogsChanged;
        DataContext = ViewModel;
        UpdatePresentation();
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ViewModel.TestResultsColumnNames))
        {
            TestResultsGrid.Columns.Clear();
            foreach (var name in ViewModel.TestResultsColumnNames)
            {
                TestResultsGrid.Columns.Add(new DataGridTextColumn
                {
                    Header = name,
                    Width = new DataGridLength(1, DataGridLengthUnitType.Star),
                    Binding = new Binding(".")
                    {
                        Mode = BindingMode.OneWay,
                        Converter = new FuncValueConverter<FlowBlockOutDataset, string?>(dataset =>
                            dataset?.FieldValueMappings.FirstOrDefault(mapping => mapping.Field.Name == name)?.Value)
                    }
                });
            }
        }
        UpdatePresentation();
    }

    private void LogsChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs args) => UpdatePresentation();

    private void UpdatePresentation()
    {
        var editable = !_readOnly && !ViewModel.IsExecuting;
        ConfigurationHeader.IsEnabled = editable;
        DatasetSurface.IsEnabled = editable;
        ExpectationSurface.IsEnabled = editable;
        ExecuteButton.IsEnabled = editable;
        ApplyButton.IsEnabled = editable && ViewModel.CanApply;
        SaveButton.IsEnabled = editable && ViewModel.CanApply;
        BackButton.IsEnabled = !ViewModel.IsExecuting;
        RuntimeLogsTab.IsVisible = ViewModel.IsExecuting || ViewModel.RuntimeLogs.Count > 0;
        ResultsTab.IsVisible = ViewModel.TestResults.Count > 0;
        ResultsEmpty.IsVisible = ViewModel.TestResults.Count == 0;
        LogsEmpty.IsVisible = ViewModel.RuntimeLogs.Count == 0;
    }

    private static void PopulateHelp(StackPanel panel, string prefix, int count)
    {
        for (var index = 1; index <= count; index++)
            panel.Children.Add(new TextBlock { Text = Text(prefix + index), TextWrapping = TextWrapping.Wrap });
    }

    private void ConfigureLogColumns()
    {
        foreach (var (header, property, width) in new[]
        {
            ("GridViewColumn_Timestamp", "Timestamp", 140),
            ("GridViewColumn_LogLevel", "LogLevel", 100),
            ("GridViewColumn_Message", "Message", 600)
        })
        {
            LogsGrid.Columns.Add(new DataGridTextColumn { Header = Text(header), Binding = new Binding(property), Width = new DataGridLength(width) });
        }
        var open = new MenuItem { Header = Text("MenuItem_OpenInEditor") };
        open.Click += (_, _) => ViewModel.OpenInEditorCommand.Execute(LogsGrid.SelectedItem);
        LogsGrid.ContextMenu = new ContextMenu { ItemsSource = new[] { open } };
        var output = new MenuItem { Header = Text("MenuItem_OpenInEditor") };
        output.Click += (_, _) => ViewModel.OpenInEditorCommand.Execute(TestResultsGrid.SelectedItem);
        TestResultsGrid.ContextMenu = new ContextMenu { ItemsSource = new[] { output } };
    }

    private void Back_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs args) => _transaction.Cancel();
    private void Apply_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs args)
    {
        CommitGridEdits();
        if (!_readOnly)
            _transaction.Apply();
    }

    private void Save_Click(object? sender, global::Avalonia.Interactivity.RoutedEventArgs args)
    {
        CommitGridEdits();
        if (!_readOnly)
            _transaction.Save();
    }

    private void CommitGridEdits()
    {
        ExpectationsGrid.CommitEdit(DataGridEditingUnit.Cell, true);
        ExpectationsGrid.CommitEdit(DataGridEditingUnit.Row, true);
    }

    private void ReleaseModel()
    {
        if (ViewModel == null)
            return;

        ViewModel.PropertyChanged -= ModelChanged;
        ViewModel.RuntimeLogs.CollectionChanged -= LogsChanged;
        ViewModel.DetachValidationSubscriptions();
    }

    protected override void OnClosing(WindowClosingEventArgs args)
    {
        if (ViewModel.IsExecuting)
            args.Cancel = true;
        base.OnClosing(args);
    }

    protected override void OnClosed(EventArgs args)
    {
        ReleaseModel();
        _transaction.Rollback();
        base.OnClosed(args);
    }

    private static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(TestDefinitionTexts));
}

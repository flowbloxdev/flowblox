using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.UICore.Manager;
using FlowBloxSampleExtension.Models.FlowBlocks.SampleCategory;
using FlowBloxSampleExtension.UI.ViewModels;

namespace FlowBloxSampleExtension.UI.Views;

public partial class SampleWindow : Window
{
    private readonly FlowBloxTransactionEventHandler _transaction;

    public SampleWindow(SampleExtensionFlowBlock component)
    {
        InitializeComponent();

        var model = new SampleWindowViewModel();
        DataContext = model;
        _transaction = new FlowBloxTransactionEventHandler(
            component,
            workingCopyOpened: workingCopy => model.Open((SampleExtensionFlowBlock)workingCopy),
            canCommit: () => model.CanCommit,
            completed: result => Close(result));
        _transaction.Open();
    }

    private void Back_Click(object? sender, RoutedEventArgs args) => _transaction.Cancel();

    private void Apply_Click(object? sender, RoutedEventArgs args) => _transaction.Apply();

    private void Save_Click(object? sender, RoutedEventArgs args) => _transaction.Save();

    protected override void OnClosed(EventArgs args)
    {
        _transaction.Rollback();
        base.OnClosed(args);
    }
}

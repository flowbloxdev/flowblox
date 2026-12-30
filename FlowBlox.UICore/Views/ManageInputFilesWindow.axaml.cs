using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.ViewModels;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.FieldSelection;
using FlowBlox.UICore.Shared.Utilities;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ManageInputFilesWindow : Window
{
    public ManageInputFilesWindow(FlowBloxProject project, bool readOnly = false)
    {
        InitializeComponent();
        ViewModel = new ManageInputFilesViewModel(this, project, readOnly);
        DataContext = ViewModel;
        Closing += (_, args) => args.Cancel = ViewModel.IsBusy;
    }

    public ManageInputFilesViewModel ViewModel { get; }

    private async void InsertPlaceholder_Click(object? sender, RoutedEventArgs e)
    {
        var control = sender as Control;
        var panel = control?.GetVisualAncestors().OfType<DockPanel>().FirstOrDefault();
        var textBox = panel?.Children.OfType<TextBox>().FirstOrDefault();
        if (textBox != null)
            await SelectPlaceholderAsync(textBox);
    }

    private async void Command_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox || e.Key != Key.F || e.KeyModifiers != KeyModifiers.Control)
            return;
        e.Handled = true;
        await SelectPlaceholderAsync(textBox);
    }

    private async Task SelectPlaceholderAsync(TextBox textBox)
    {
        if (ViewModel.IsReadOnly || textBox.DataContext is not FlowBloxInputFile inputFile)
            return;
        var dialog = new FieldSelectionWindow(new FieldSelectionWindowArgs
        {
            SelectionMode = FieldSelectionMode.InputFiles,
            AllowedFieldSelectionModes = [FieldSelectionMode.InputFiles],
            MultiSelect = false,
            InputFileElements = ViewModel.GetInputFilePlaceholderElements(inputFile)
        })
        {
            Icon = Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        if (await dialog.ShowDialog<bool>(this) && dialog.Result != null)
            PropertyTextInsertion.ApplyInputFileElementsToTextBox(dialog.Result.SelectedInputFiles, new PropertyTextEditor(textBox));
    }

    protected override void OnClosed(EventArgs e)
    {
        ViewModel.Dispose();
        base.OnClosed(e);
    }
}

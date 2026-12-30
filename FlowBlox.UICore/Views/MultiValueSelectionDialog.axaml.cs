using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class MultiValueSelectionDialog : Window
{
    public MultiValueSelectionDialog()
    {
        InitializeComponent();
    }

    public MultiValueSelectionDialog(string title, string description, GenericSelectionHandler selection) : this()
    {
        DataContext = new MultiValueSelectionDialogViewModel(title, description, selection);
    }

    public DisplayItem? SelectedItem => (DataContext as MultiValueSelectionDialogViewModel)?.SelectedItem;

    private void Back_Click(object? sender, RoutedEventArgs args) => Close(false);

    private void Confirm_Click(object? sender, RoutedEventArgs args)
    {
        if (SelectedItem != null)
            Close(true);
    }
}

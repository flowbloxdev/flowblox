using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Avalonia.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class UnusedRequiredFieldsWindow : Window
{
    public UnusedRequiredFieldsWindow() : this(Array.Empty<FieldElement>())
    {
    }

    public UnusedRequiredFieldsWindow(IEnumerable<FieldElement> fields)
    {
        InitializeComponent();
        ViewModel = new UnusedRequiredFieldsViewModel(fields);
        DataContext = ViewModel;
    }

    public UnusedRequiredFieldsViewModel ViewModel { get; }
    private void SelectAll_Click(object? sender, RoutedEventArgs args) => ViewModel.SelectAll(true);
    private void DeselectAll_Click(object? sender, RoutedEventArgs args) => ViewModel.SelectAll(false);
    private void Back_Click(object? sender, RoutedEventArgs args) => Close(false);
    private void Continue_Click(object? sender, RoutedEventArgs args) => Close(true);
}

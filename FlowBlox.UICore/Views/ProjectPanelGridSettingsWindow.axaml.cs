using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProjectPanelGridSettingsWindow : Window
{
    public ProjectPanelGridSettingsWindow()
    {
        InitializeComponent();
    }

    public ProjectPanelGridSettingsWindow(FlowBloxProject project) : this()
    {
        DataContext = new ProjectPanelGridSettingsViewModel(project);
    }

    private void Back_Click(object? sender, RoutedEventArgs args) => Close(false);

    private async void Save_Click(object? sender, RoutedEventArgs args)
    {
        if (DataValidationErrors.GetHasErrors(GridWidthTextBox) || DataValidationErrors.GetHasErrors(GridHeightTextBox))
            return;

        if (DataContext is not ProjectPanelGridSettingsViewModel viewModel)
            return;
        if (!viewModel.TrySave(out var validationMessage))
        {
            await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
                validationMessage,
                GridSettingsTexts.Get("Validation_Title"),
                FlowBloxMessageBoxTypes.Information);
            return;
        }
        Close(true);
    }
}

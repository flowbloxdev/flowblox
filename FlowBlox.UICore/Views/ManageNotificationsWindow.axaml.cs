using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ManageNotificationsWindow : Window
{
    public ManageNotificationsWindow()
    {
        InitializeComponent();
    }

    public ManageNotificationsWindow(BaseFlowBlock flowBlock) : this()
    {
        DataContext = new ManageNotificationOverridesViewModel(flowBlock, Close, ConfirmResetAsync);
    }

    private async Task<bool> ConfirmResetAsync() => await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
        .ShowMessageBoxAsync(NotificationTexts.Get("ResetConfirmation_Message"), NotificationTexts.Get("Title"), FlowBloxMessageBoxTypes.Question)
        == FlowBloxMessageBoxDialogResult.Yes;

    private void Save_Click(object? sender, RoutedEventArgs args)
    {
        if (NotificationsGrid.CommitEdit(DataGridEditingUnit.Row, true) && DataContext is ManageNotificationOverridesViewModel viewModel)
            viewModel.SaveCommand.Execute(null);
    }
}

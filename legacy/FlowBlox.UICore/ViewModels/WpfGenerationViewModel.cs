using System.Windows;
using FlowBlox.UICore.Models;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.ViewModels;

public sealed class GenerationViewModel : GenerationViewModelBase
{
    private readonly SynchronizationContext _uiContext = SynchronizationContext.Current;

    public Window OwnerWindow { get; set; }

    protected override Task ReportErrorAsync(string message) =>
        MessageBoxHelper.ShowMessageBoxAsync(OwnerWindow as MetroWindow, MessageBoxType.Error, message);

    protected override void OpenLog(RuntimeLog log) =>
        FlowBloxEditingHelper.OpenUsingEditor(log.Message, $"{log.Timestamp}_{log.LogLevel}");

    protected override void PostToUi(Action action) =>
        SynchronizationContextHelper.PostToUi(_uiContext, action);
}

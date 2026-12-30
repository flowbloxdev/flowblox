using Avalonia.Threading;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Models;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class GenerationViewModel(Action<RuntimeLog> openLog) : global::FlowBlox.UICore.ViewModels.GenerationViewModelBase
{
    protected override async Task ReportErrorAsync(string message) =>
        await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
            .ShowMessageBoxAsync(message, GenerationTexts.Get("Title"), FlowBloxMessageBoxTypes.Error);

    protected override void OpenLog(RuntimeLog log) => openLog(log);

    protected override void PostToUi(Action action) => Dispatcher.UIThread.Post(action);
}

using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Keeps shared dialog models on the existing asynchronous application message service.
/// </summary>
public sealed class DialogMessages(Type resourceType, string titleKey)
{
    public async Task ShowAsync(FlowBloxMessageBoxTypes type, string message) =>
        await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
            message, FlowBloxResourceUtil.GetLocalizedString(titleKey, resourceType), type);

    public async Task<bool> QuestionAsync(string title, string message, string affirmative, string negative) =>
        await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
            message, title, affirmative, negative, FlowBloxMessageBoxDialogResult.No) == FlowBloxMessageBoxDialogResult.Yes;
}

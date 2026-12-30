using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.PopUp.Views;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class NativeComponentGuidanceService : IComponentGuidanceService
{
    private readonly ComponentPopupCatalog _catalog;
    private readonly IFlowBloxMessageBoxService _messages;

    public NativeComponentGuidanceService(IEnumerable<IComponentPopupProvider> providers, IFlowBloxMessageBoxService messages)
    {
        _catalog = new ComponentPopupCatalog(providers);
        _messages = messages;
    }

    public Task<bool> ShowAsync(object target, ComponentPopupEvent popupEvent = ComponentPopupEvent.Open, bool force = false) =>
        ShowContentAsync(_catalog.Find(target, popupEvent)?.CreateContent(target, force));

    public async Task<bool> ShowContentAsync(ComponentPopupContent content)
    {
        if (content == null || content.Items.Count == 0)
            return false;

        try
        {
            var completed = await NativeDialogHost.ShowAsync(new ComponentPopupWindow(content));
            if (completed)
                content.Complete();
            return true;
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to display or complete component guidance.", exception);
            await _messages.ShowMessageBoxAsync(
                exception.Message,
                FlowBloxResourceUtil.GetLocalizedString("Global_ValidationFailed_Title"),
                FlowBloxMessageBoxTypes.Error);
            return false;
        }
    }
}

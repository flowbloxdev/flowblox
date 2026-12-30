using FlowBlox.UICore.PopUp.Provider;

namespace FlowBlox.UICore.Shared.Interfaces;

/// <summary>
/// Presents registered guidance through the active desktop's current owner.
/// </summary>
public interface IComponentGuidanceService
{
    Task<bool> ShowAsync(object target, ComponentPopupEvent popupEvent = ComponentPopupEvent.Open, bool force = false);
    Task<bool> ShowContentAsync(ComponentPopupContent content);
}

using FlowBlox.Core.Models.QuickStarts;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// DI extension point for content. Callers use IQuickStartService or IQuickStartViewService.
/// </summary>
public interface IComponentPopupProvider
{
    Type TargetType { get; }
    QuickStartEvent PopupEvent { get; }
    string OptionKey { get; }
    bool CanShowFor(object target, QuickStartEvent popupEvent);
    bool IsQuickStart => false;
    string QuickStartTitle => TargetType.Name;
    QuickStartDisplayMode DisplayMode => QuickStartDisplayMode.OnFirstUse;
    QuickStartDefinition CreateQuickStart() => null;
    QuickStartDefinition CreateDefinition(object target) => CreateQuickStart();
}

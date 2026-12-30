namespace FlowBlox.UICore.PopUp.Provider
{
    public interface IComponentPopupProvider
    {
        Type TargetType { get; }

        ComponentPopupEvent PopupEvent { get; }

        string OptionKey { get; }

        bool CanShowFor(object target, ComponentPopupEvent popupEvent);

        /// <summary>
        /// Includes target-independent guidance in the Help menu.
        /// </summary>
        bool IsQuickStart => false;

        string QuickStartTitle => TargetType.Name;

        ComponentPopupContent CreateQuickStartContent() => null;

        ComponentPopupContent CreateContent(object target, bool force = false);
    }
}

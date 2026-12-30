using FlowBlox.Core.Util.Execution;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util;

namespace FlowBlox.UICore.PopUp.Provider
{
    public abstract class ComponentPopupProviderBase<TTarget> : IComponentPopupProvider
    {
        public Type TargetType => typeof(TTarget);

        public virtual ComponentPopupEvent PopupEvent => ComponentPopupEvent.Open;

        public abstract string OptionKey { get; }

        protected abstract string WindowTitle { get; }

        protected abstract IReadOnlyList<ComponentPopupItem> CreateItems(TTarget target);

        public bool CanShowFor(object target, ComponentPopupEvent popupEvent)
        {
            return target is TTarget && popupEvent == this.PopupEvent;
        }

        /// <summary>
        /// Open guidance is listed automatically in Help. Instance-specific providers can opt out.
        /// </summary>
        public virtual bool IsQuickStart => PopupEvent == ComponentPopupEvent.Open;

        public virtual string QuickStartTitle => ExecutionEnvironmentPrerequisites.GetQuickStartName(typeof(TTarget), WindowTitle);

        /// <summary>
        /// Manual guidance is independent of a configured component and does not change onboarding state.
        /// Override CreateQuickStartItems when guidance normally depends on instance data.
        /// </summary>
        public ComponentPopupContent CreateQuickStartContent()
        {
            if (!IsQuickStart)
                return null;

            var items = CreateQuickStartItems();
            return items.Count == 0 ? null : new ComponentPopupContent(WindowTitle, items);
        }

        protected virtual IReadOnlyList<ComponentPopupItem> CreateQuickStartItems() => CreateItems(default);

        public ComponentPopupContent CreateContent(object target, bool force = false)
        {
            if (target is not TTarget typedTarget)
                return null;

            var options = FlowBloxOptions.GetOptionInstance();
            var option = EnsureOption(options);
            if (!force && option.GetValueBoolean())
                return null;

            var items = CreateItems(typedTarget);
            if (items.Count == 0)
                return null;

            return new ComponentPopupContent(WindowTitle, items, OptionKey);
        }

        private OptionElement EnsureOption(FlowBloxOptions options)
        {
            var option = options.GetOption(OptionKey);
            if (option != null)
                return option;

            option = new OptionElement(
                OptionKey,
                bool.FalseString,
                "Tracks whether this component guidance has been completed.",
                OptionElement.OptionType.Boolean);

            options.OptionCollection[OptionKey] = option;
            options.Save();
            return option;
        }
    }
}

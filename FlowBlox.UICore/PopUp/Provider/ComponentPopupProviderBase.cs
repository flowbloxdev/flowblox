using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Util.Execution;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Supplies localized content and default presentation policy. The content and view services own user state and presentation.
/// </summary>
public abstract class ComponentPopupProviderBase<TTarget> : IComponentPopupProvider
{
    public Type TargetType => typeof(TTarget);
    public virtual QuickStartEvent PopupEvent => QuickStartEvent.Open;
    public abstract string OptionKey { get; }
    public virtual QuickStartDisplayMode DisplayMode => QuickStartDisplayMode.OnFirstUse;
    public virtual bool IsQuickStart => PopupEvent == QuickStartEvent.Open;
    public virtual string QuickStartTitle => ExecutionEnvironmentPrerequisites.GetQuickStartName(typeof(TTarget), WindowTitle);
    protected abstract string WindowTitle { get; }
    protected abstract IReadOnlyList<QuickStartStep> CreateItems(TTarget target);

    public bool CanShowFor(object target, QuickStartEvent popupEvent)
    {
        return target is TTarget && popupEvent == PopupEvent;
    }

    public QuickStartDefinition CreateDefinition(object target)
    {
        return target is TTarget typedTarget ? CreateDefinition(CreateItems(typedTarget)) : null;
    }

    public QuickStartDefinition CreateQuickStart()
    {
        return IsQuickStart ? CreateDefinition(CreateQuickStartItems()) : null;
    }

    /// <summary>
    /// Override when ordinary guidance depends on instance data. Never construct a component for generic guidance.
    /// </summary>
    protected virtual IReadOnlyList<QuickStartStep> CreateQuickStartItems() => CreateItems(default);

    private QuickStartDefinition CreateDefinition(IReadOnlyList<QuickStartStep> steps)
    {
        return new QuickStartDefinition(TargetType, WindowTitle, steps, DisplayMode, QuickStartTitle);
    }
}

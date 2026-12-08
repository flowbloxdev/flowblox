using FlowBlox.Core.Models.QuickStarts;
using System.Windows;
using FlowBlox.Core.Models.Runtime;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Displays guidance obtained from the separate UI-independent Quick Start service.
/// </summary>
public interface IQuickStartViewService
{
    Window CreateWindow(Type targetType);
    void RequestSetupGuidance(object execution, IEnumerable<ExecutionEnvironmentPrerequisiteFailure> failures);
    bool ShowFor(object target, Window owner = null);
    bool ShowFor(object target, QuickStartEvent popupEvent, Window owner = null);
    bool ShowForForced(object target, QuickStartEvent popupEvent = QuickStartEvent.Open, Window owner = null);
    bool HasProviderFor(object target, QuickStartEvent popupEvent = QuickStartEvent.Open);
}

using System.Windows;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.UICore.PopUp.Views;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Presents Quick Start definitions supplied by the content service and forwards prerequisite guidance to the desktop host.
/// </summary>
public sealed class QuickStartViewService : IQuickStartViewService
{
    private readonly IQuickStartService _quickStartService;
    private readonly ExecutionEnvironmentPrerequisiteQuickStartService _prerequisiteQuickStartService;

    public QuickStartViewService(
        IQuickStartService quickStartService,
        ExecutionEnvironmentPrerequisiteQuickStartService prerequisiteQuickStartService = null)
    {
        _quickStartService = quickStartService;
        _prerequisiteQuickStartService = prerequisiteQuickStartService;
    }

    public Window CreateWindow(Type targetType)
    {
        return CreateWindow(_quickStartService.Get(targetType), null);
    }

    public void RequestSetupGuidance(object execution, IEnumerable<ExecutionEnvironmentPrerequisiteFailure> failures)
    {
        _prerequisiteQuickStartService?.RequestFor(execution, failures);
    }

    public bool ShowFor(object target, Window owner = null) =>
        ShowFor(target, QuickStartEvent.Open, owner);

    public bool ShowFor(object target, QuickStartEvent quickStartEvent, Window owner = null) =>
        Show(target, quickStartEvent, owner, force: false);

    public bool ShowForForced(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open, Window owner = null) =>
        Show(target, quickStartEvent, owner, force: true);

    public bool HasProviderFor(object target, QuickStartEvent quickStartEvent = QuickStartEvent.Open)
    {
        return _quickStartService.HasDefinitionFor(target, quickStartEvent);
    }

    private bool Show(object target, QuickStartEvent quickStartEvent, Window owner, bool force)
    {
        var definition = force
            ? _quickStartService.Get(target, quickStartEvent)
            : _quickStartService.GetForAutomaticDisplay(target, quickStartEvent);
        var window = CreateWindow(definition, owner);
        if (window == null)
            return false;

        if (window.ShowDialog() == true)
            _quickStartService.UpdateMetadata(target, quickStartEvent, new QuickStartMetadata { Visible = false });
        return true;
    }

    private static Window CreateWindow(QuickStartDefinition definition, Window owner)
    {
        if (definition == null || definition.Steps.Count == 0)
            return null;

        var effectiveOwner = owner ?? Application.Current?.Windows.OfType<Window>().FirstOrDefault(window => window.IsActive);
        return new ComponentPopupWindow(definition)
        {
            Owner = effectiveOwner,
            WindowStartupLocation = effectiveOwner != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen
        };
    }
}

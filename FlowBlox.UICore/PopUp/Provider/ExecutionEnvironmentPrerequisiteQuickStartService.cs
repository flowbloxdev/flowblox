using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.QuickStarts;
using System.Runtime.CompilerServices;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using Texts = FlowBlox.UICore.Resources.ClassResources.ExecutionEnvironmentPrerequisiteQuickStartService;

namespace FlowBlox.UICore.PopUp.Provider;

/// <summary>
/// Offers registered execution-environment setup guidance once per provider and execution, independently of onboarding state.
/// </summary>
public sealed class ExecutionEnvironmentPrerequisiteQuickStartService
{
    private readonly IQuickStartService _quickStartService;
    private readonly IExecutionEnvironmentPrerequisiteQuickStartHost _host;
    private readonly IFlowBloxMessageBoxService _messages;
    private readonly ConditionalWeakTable<object, HashSet<string>> _requested = new();
    private readonly Queue<(QuickStartDefinition Definition, string ComponentName)> _pending = new();
    private bool _showing;

    public ExecutionEnvironmentPrerequisiteQuickStartService(
        IQuickStartService quickStartService,
        IExecutionEnvironmentPrerequisiteQuickStartHost host,
        IFlowBloxMessageBoxService messages)
    {
        _quickStartService = quickStartService;
        _host = host;
        _messages = messages;
    }

    public void RequestFor(object execution, IEnumerable<ExecutionEnvironmentPrerequisiteFailure> failures)
    {
        if (execution == null || failures == null)
            return;

        var requested = _requested.GetOrCreateValue(execution);
        foreach (var failure in failures)
        {
            if (failure == null)
                continue;

            // Match only registered providers. Runner data never causes assembly loading or target instantiation.
            var definition = _quickStartService.Get(
                failure.QuickStartTargetTypeName,
                failure.QuickStartTargetAssemblyName);
            if (definition == null)
                continue;

            lock (requested)
            {
                if (!requested.Add(definition.TargetType.AssemblyQualifiedName))
                    continue;
            }

            _host.Post(() => Enqueue(definition, failure.ComponentName));
        }
    }

    private void Enqueue(QuickStartDefinition definition, string componentName)
    {
        _pending.Enqueue((definition, componentName));
        if (_showing)
            return;

        _showing = true;
        try
        {
            while (_pending.TryDequeue(out var next))
            {
                try
                {
                    var component = string.IsNullOrWhiteSpace(next.ComponentName)
                        ? next.Definition.DisplayName
                        : next.ComponentName;
                    var message = string.Format(
                        FlowBloxResourceUtil.GetLocalizedString(nameof(Texts.SetupQuestion), typeof(Texts)),
                        component);
                    var title = FlowBloxResourceUtil.GetLocalizedString(nameof(Texts.SetupTitle), typeof(Texts));
                    if (_messages.ShowMessageBox(message, title, FlowBloxMessageBoxTypes.Question) == FlowBloxMessageBoxDialogResult.Yes)
                        _host.Show(next.Definition.TargetType);
                }
                catch (Exception exception)
                {
                    FlowBloxLogManager.Instance.GetLogger().Error(
                        $"Failed to show execution-environment Quick Start for '{next.Definition.TargetType.FullName}'.", exception);
                }
            }
        }
        finally
        {
            _showing = false;
        }
    }
}

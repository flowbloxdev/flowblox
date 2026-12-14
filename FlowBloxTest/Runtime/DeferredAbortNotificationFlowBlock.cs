using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;

namespace FlowBloxTest.Runtime;

public sealed class DeferredAbortNotificationFlowBlock : BaseFlowBlock
{
    public const string InitialMessage = "Original failure without notification.";
    public const string InitialDiagnostic = "Original abort diagnostic.";
    public const string NotificationDiagnostic = "Deferred block notification diagnostic.";
    public bool IncludeInitialException { get; set; }

    public override FlowBlockCategory GetCategory() => FlowBlockCategory.ControlFlow;

    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;

    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(FailureNotifications)];

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            runtime.Report("Non-aborting warning.", FlowBloxLogLevel.Warning,
                new InvalidOperationException("Earlier warning diagnostic."));
            runtime.Report(InitialMessage, FlowBloxLogLevel.Error,
                IncludeInitialException ? new InvalidOperationException(InitialDiagnostic) : null);
            CreateNotification(runtime, FailureNotifications.Failed,
                new InvalidOperationException(NotificationDiagnostic));
            ExecuteNextFlowBlocks(runtime);
        });
    }

    public enum FailureNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Deferred failure")]
        Failed
    }
}

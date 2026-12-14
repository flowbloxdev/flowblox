using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBloxTest.FlowBlocks;
using FlowBloxTest.Runtime;

namespace FlowBloxTest.Notifications;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class PreconditionNotificationLevelTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow(NotificationType.None, false)]
    [DataRow(NotificationType.None, true)]
    [DataRow(NotificationType.Warning, false)]
    [DataRow(NotificationType.Warning, true)]
    [DataRow(NotificationType.Error, false)]
    [DataRow(NotificationType.Error, true)]
    public void FailedGuardUsesTheConfiguredLevelForAllLogsAndStillSkipsExecution(NotificationType level, bool requiredField)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = CreateFlowBlock<UnresolvedFieldProbeFlowBlock>();
        var field = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Text, "DemoGuard");
        var executed = false;
        block.Observe = () => executed = true;
        if (requiredField)
        {
            field.StringValue = string.Empty;
            block.RequiredFields.Add(field);
        }
        else
        {
            field.StringValue = "Other";
            block.ActivationConditions.Add(new FieldLogicalComparisonCondition
            {
                FieldElement = field,
                Operator = ComparisonOperator.Equals,
                Value = "Expected"
            });
        }

        block.OverrideNotificationType(BaseFlowBlock.BaseFlowBlockNotifications.PreconditionsNotMet, level);
        var runtime = new TransientRuntime(project);
        var logs = new List<FlowBloxLogLevel>();
        runtime.LogMessageCreated += (_, _, severity) =>
        {
            if (severity == FlowBloxLogLevel.Warning || severity == FlowBloxLogLevel.Error)
                logs.Add(severity);
        };

        Assert.IsFalse(block.Execute(runtime, null!));

        Assert.IsFalse(executed);
        if (level == NotificationType.None)
        {
            Assert.IsEmpty(logs);
        }
        else
        {
            var expected = level == NotificationType.Error ? FlowBloxLogLevel.Error : FlowBloxLogLevel.Warning;
            Assert.IsTrue(logs.Count > 0);
            Assert.IsTrue(logs.All(severity => severity == expected));
        }
    }
}

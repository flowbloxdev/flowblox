using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBloxTest.FlowBlocks;
using FlowBloxTest.Helper;

namespace FlowBloxTest.Notifications;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class LocalizedPreconditionLogTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow("de-DE", "ist gleich", "UND", "ODER")]
    [DataRow("en-US", "equals", "AND", "OR")]
    public void GuardFailure_LogsLocalizedComparisonAndNestedLogicalOperators(
        string cultureName,
        string comparison,
        string andOperator,
        string orOperator)
    {
        using var culture = new UICultureScope(cultureName);
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var field = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Text, "DemoState");
        field.StringValue = "Other";
        var block = CreateFlowBlock<StartFlowBlock>();
        block.ActivationConditions.Add(new FieldLogicalComparisonCondition
        {
            FieldElement = field,
            Operator = ComparisonOperator.Equals,
            Value = "Ready"
        });
        var group = new LogicalGroupCondition { LogicalOperator = LogicalOperator.And };
        group.Conditions.Add(new FieldLogicalComparisonCondition
        {
            FieldElement = field,
            Operator = ComparisonOperator.Equals,
            Value = "Open"
        });
        group.Conditions.Add(new FieldLogicalComparisonCondition
        {
            FieldElement = field,
            Operator = ComparisonOperator.Equals,
            Value = "Closed",
            LogicalOperator = LogicalOperator.Or
        });
        block.ActivationConditions.Add(group);
        var runtime = new TransientRuntime(project);
        string? details = null;
        runtime.LogEntryCreated += (_, message, _, _) =>
        {
            if (message.StartsWith("Preconditions not met:", StringComparison.Ordinal))
                details = message;
        };

        block.Execute(runtime, null!);

        Assert.IsNotNull(details);
        StringAssert.Contains(details, comparison + " \"Ready\"");
        StringAssert.Contains(details, " " + andOperator + " ");
        StringAssert.Contains(details, " " + orOperator + " ");
    }
}

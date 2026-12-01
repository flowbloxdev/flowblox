using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Logic;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Test.Runtime;

namespace FlowBloxTest.FlowBlocks.Logic;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ValidationFlowBlockTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow(FlowBloxLogLevel.Info)]
    [DataRow(FlowBloxLogLevel.Warning)]
    public void InvalidInput_EmitsResolvedMessageAndSeverityWithoutLosingTheResult(FlowBloxLogLevel level)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var start = CreateFlowBlock<StartFlowBlock>();
        var value = CreateUserField("Source");
        value.StringValue = "missing-file.txt";
        var block = CreateFlowBlock<ValidationFlowBlock>(start);
        block.LogLevel = level;
        block.ValidationMessage = "The configured source cannot be read: " + value.FullyQualifiedName;
        block.Conditions.Add(new FieldLogicalComparisonCondition
        {
            FieldElement = value,
            Operator = ComparisonOperator.Equals,
            Value = "valid-file.txt"
        });
        var next = CreateFlowBlock<FormatFlowBlock>(block);
        next.FormatExpression = "continued";
        var messages = new List<(string Message, FlowBloxLogLevel Level)>();
        var notifications = new List<string>();
        block.OnWarn += (_, message) => notifications.Add(message);
        block.OnError += (_, message) => notifications.Add(message);
        var runtime = new FlowBloxUnitTestRuntime(project);
        runtime.LogMessageCreated += (_, message, severity) => messages.Add((message, severity));

        runtime.Execute();

        Assert.AreEqual(level == FlowBloxLogLevel.Error ? "false" : "true", Output(block, ValidationDestinations.Success).StringValue);
        Assert.AreEqual(level.ToString(), Output(block, ValidationDestinations.LogLevel).StringValue);
        var resolved = "The configured source cannot be read: missing-file.txt";
        Assert.AreEqual(resolved, Output(block, ValidationDestinations.LogMessage).StringValue);
        Assert.IsTrue(messages.Contains((resolved, level)));
        Assert.AreEqual(level == FlowBloxLogLevel.Info ? 0 : 1, notifications.Count);
        Assert.IsTrue(notifications.All(message => message == "Validation failed"));
        Assert.AreEqual("continued", next.ResultField.StringValue);
    }

    [TestMethod]
    public void ValidNestedConditionGroup_ProducesSuccessAndNoValidationLog()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var start = CreateFlowBlock<StartFlowBlock>();
        var value = CreateUserField("Source");
        value.StringValue = "localhost/recipes";
        var block = CreateFlowBlock<ValidationFlowBlock>(start);
        block.ValidationMessage = "Invalid source";
        block.Conditions.Add(new FieldLogicalComparisonCondition
        {
            FieldElement = value,
            Operator = ComparisonOperator.HasValue
        });
        block.Conditions.Add(new LogicalGroupCondition
        {
            Conditions =
            [
                new FieldLogicalComparisonCondition { FieldElement = value, Operator = ComparisonOperator.Contains, Value = "https://" },
                new FieldLogicalComparisonCondition { LogicalOperator = LogicalOperator.Or, FieldElement = value, Operator = ComparisonOperator.Contains, Value = "localhost/" }
            ]
        });
        var runtime = new FlowBloxUnitTestRuntime(project);
        var messages = new List<string>();
        runtime.LogMessageCreated += (_, message, _) => messages.Add(message);

        runtime.Execute();

        Assert.AreEqual("true", Output(block, ValidationDestinations.Success).StringValue);
        Assert.AreEqual(string.Empty, Output(block, ValidationDestinations.LogMessage).StringValue);
        Assert.AreEqual(string.Empty, Output(block, ValidationDestinations.LogLevel).StringValue);
        Assert.IsFalse(messages.Contains("Invalid source"));
    }

    [TestMethod]
    public void Error_AbortsBeforeSuccessorsAndRetainsTheMappedFailureResult()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var start = CreateFlowBlock<StartFlowBlock>();
        var input = CreateUserField("RequiredValue");
        var block = CreateFlowBlock<ValidationFlowBlock>(start);
        block.ValidationMessage = "A required value is missing.";
        block.Conditions.Add(new FieldLogicalComparisonCondition { FieldElement = input, Operator = ComparisonOperator.HasValue });
        var message = Output(block, ValidationDestinations.LogMessage);
        message.Name = "Details";
        var next = CreateFlowBlock<FormatFlowBlock>(block);
        next.FormatExpression = "must not run";
        var runtime = new FlowBloxUnitTestRuntime(project);

        runtime.Execute();

        Assert.IsTrue(runtime.Aborted);
        Assert.AreEqual("A required value is missing.", runtime.CancellationContext.Reason);
        Assert.IsTrue(string.IsNullOrEmpty(next.ResultField.StringValue));
        var output = block.GridElementResult.Results.Single().FieldValueMappings;
        Assert.AreEqual("A required value is missing.", output.Single(mapping => mapping.Field == message).Value);
        Assert.AreEqual("false", output.Single(mapping => mapping.Field == Output(block, ValidationDestinations.Success)).Value);
    }

    [TestMethod]
    [DataRow(NotificationType.Warning, "Warning")]
    [DataRow(NotificationType.None, "None")]
    public void NotificationOverride_PreventsAnUnwantedErrorAbort(NotificationType notificationType, string expectedLevel)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var start = CreateFlowBlock<StartFlowBlock>();
        var input = CreateUserField("RequiredValue");
        var block = CreateFlowBlock<ValidationFlowBlock>(start);
        block.ValidationMessage = "Required input is missing.";
        block.Conditions.Add(new FieldLogicalComparisonCondition { FieldElement = input, Operator = ComparisonOperator.HasValue });
        block.OverrideNotificationType(ValidationFlowBlock.ValidationNotifications.ValidationError, notificationType);
        var next = CreateFlowBlock<FormatFlowBlock>(block);
        next.FormatExpression = "continued";
        var runtime = new FlowBloxUnitTestRuntime(project);

        runtime.Execute();

        Assert.IsFalse(runtime.Aborted);
        Assert.AreEqual("true", Output(block, ValidationDestinations.Success).StringValue);
        Assert.AreEqual(expectedLevel, Output(block, ValidationDestinations.LogLevel).StringValue);
        Assert.AreEqual("continued", next.ResultField.StringValue);
    }

    private static FieldElement Output(ValidationFlowBlock block, ValidationDestinations destination) =>
        block.ResultFields.Single(mapping => mapping.EnumValue == destination).ResultField;
}

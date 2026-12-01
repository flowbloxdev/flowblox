using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.Logic;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.FlowBlocks.Logic;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class MultiDecisionFlowBlockTests : FlowBloxTestsBase
{
    [TestMethod]
    public void SequentialRuntime_UnifiesRowsAndClearsTheOtherBranchBeforeDecisions()
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var firstValues = CreateUserField("FirstValues");
        firstValues.StringValue = "A1,A2";
        var secondValues = CreateUserField("SecondValues");
        secondValues.StringValue = "B1";
        var first = CreateFlowBlock<SplitFlowBlock>(start);
        first.InputField = firstValues;
        var second = CreateFlowBlock<SplitFlowBlock>(start);
        second.InputField = secondValues;
        var decision = CreateFlowBlock<MultiDecisionFlowBlock>(first);
        decision.AssociatedIterationContext = start;
        decision.InputBehaviorAssignments.Single().Behavior = InputBehavior.Sequential;
        decision.ReferencedFlowBlocks.Add(second);
        var value = new FieldElement { Name = "Value", Source = decision };
        var otherBranch = new FieldElement { Name = "OtherBranch", Source = decision };
        decision.MappingEntries.Add(new FieldDecisionMapping
        {
            Field = value,
            Decisions =
            [
                new() { FieldElement = first.ResultField, Operator = ComparisonOperator.HasValue },
                new() { FieldElement = second.ResultField, Operator = ComparisonOperator.HasValue }
            ]
        });
        decision.MappingEntries.Add(new FieldDecisionMapping
        {
            Field = otherBranch,
            Decisions =
            [
                new()
                {
                    FieldElement = first.ResultField,
                    Operator = ComparisonOperator.HasValue,
                    OutputValue = second.ResultField.FullyQualifiedName
                }
            ],
            FallbackValue = first.ResultField.FullyQualifiedName
        });
        var observed = new List<string>();
        var inactive = new List<string>();
        decision.OutputDatasetProcessingChanged += _ =>
        {
            if (!decision.OutputDatasetProcessingCompleted)
                return;

            observed.Add(value.StringValue);
            inactive.Add(otherBranch.StringValue);
        };

        CreateRuntimeAndExecute(project);

        CollectionAssert.AreEqual(new[] { "A1", "A2", "B1" }, observed);
        Assert.IsTrue(inactive.All(string.IsNullOrEmpty));
        Assert.IsTrue(decision.InputBehaviorAssignments.All(assignment => assignment.Behavior == InputBehavior.Sequential));
    }

    [TestMethod]
    public void Decisions_SelectFirstMatchAndApplyIndependentFallbacksWithinOneRow()
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var input = CreateUserField("Input");
        input.StringValue = "actual";
        var decision = CreateFlowBlock<MultiDecisionFlowBlock>(start);
        var matched = new FieldElement { Name = "Matched", Source = decision };
        var fallback = new FieldElement { Name = "Fallback", Source = decision };
        var empty = new FieldElement { Name = "Empty", Source = decision };
        decision.MappingEntries.Add(new FieldDecisionMapping
        {
            Field = matched,
            Decisions =
            [
                new() { FieldElement = input, Operator = ComparisonOperator.HasValue, OutputValue = "first" },
                new() { FieldElement = input, Operator = ComparisonOperator.HasValue, OutputValue = "second" }
            ]
        });
        decision.MappingEntries.Add(new FieldDecisionMapping { Field = fallback, FallbackValue = input.FullyQualifiedName });
        decision.MappingEntries.Add(new FieldDecisionMapping { Field = empty });

        CreateRuntimeAndExecute(project);

        Assert.AreEqual("first", matched.StringValue);
        Assert.AreEqual("actual", fallback.StringValue);
        Assert.IsNull(empty.StringValue);
    }
}

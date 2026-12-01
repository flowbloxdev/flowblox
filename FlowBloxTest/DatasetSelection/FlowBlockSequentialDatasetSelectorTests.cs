using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.Base.DatasetSelection;
using FlowBlox.Core.Models.FlowBlocks.IO;

namespace FlowBloxTest.DatasetSelection;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class FlowBlockSequentialDatasetSelectorTests
{
    [TestMethod]
    [DataRow(InputBehavior.First, null)]
    [DataRow(InputBehavior.Last, "last")]
    [DataRow(InputBehavior.FirstValid, "first-valid")]
    [DataRow(InputBehavior.LastValid, "last")]
    public void Sequential_AttachesSelectedSingleValueToEveryStreamRow(InputBehavior behavior, string expected)
    {
        var first = CreateInput("First");
        var second = CreateInput("Second");
        var constant = CreateInput("Constant");
        var passed = new Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>>
        {
            [first] = [Output(first.Fields[0], "A1", "A2")],
            [second] = [Output(second.Fields[0], "B1")],
            [constant] = [Output(constant.Fields[0], null, "first-valid", "last")]
        };
        var assignments = Assignments(first, second);
        assignments.Add(new InputBehaviorAssignment { FlowBlock = constant, Behavior = behavior });

        var rows = FlowBlockDatasetSelectorFactory.Create(passed, assignments).GetResults();

        Assert.AreEqual(3, rows.Count);
        CollectionAssert.AreEqual(new[] { expected, expected, expected }, Values(rows, constant.Fields[0]));
        CollectionAssert.AreEqual(new[] { "A1", "A2", null }, Values(rows, first.Fields[0]));
        CollectionAssert.AreEqual(new[] { null, null, "B1" }, Values(rows, second.Fields[0]));
    }

    [TestMethod]
    [DataRow(InputBehavior.Cross)]
    [DataRow(InputBehavior.CrossValid)]
    [DataRow(InputBehavior.RowWise)]
    [DataRow(InputBehavior.RowWiseValid)]
    public void Validation_RejectsMixedStreamModes(InputBehavior otherMode)
    {
        var block = CreateInput("Target");
        var first = CreateInput("First");
        var second = CreateInput("Second");
        block.InputBehaviorAssignments.Add(new() { FlowBlock = first, Behavior = InputBehavior.Sequential });
        block.InputBehaviorAssignments.Add(new() { FlowBlock = second, Behavior = otherMode });
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

        var valid = System.ComponentModel.DataAnnotations.Validator.TryValidateProperty(
            block.InputBehaviorAssignments,
            new System.ComponentModel.DataAnnotations.ValidationContext(block) { MemberName = nameof(block.InputBehaviorAssignments) },
            results);

        Assert.IsFalse(valid);
        Assert.AreEqual(1, results.Count);
    }

    [TestMethod]
    public void Sequential_PreservesInputAndRowOrderWithoutCombiningInputs()
    {
        var first = CreateInput("First");
        var second = CreateInput("Second");
        var passed = new Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>>
        {
            [second] = [Output(second.Fields[0], "B1")],
            [first] = [Output(first.Fields[0], "A1", "A2")]
        };

        var rows = FlowBlockDatasetSelectorFactory.Create(passed, Assignments(first, second)).GetResults();

        Assert.AreEqual(3, rows.Count);
        CollectionAssert.AreEqual(new[] { "A1", "A2", null }, Values(rows, first.Fields[0]));
        CollectionAssert.AreEqual(new[] { null, null, "B1" }, Values(rows, second.Fields[0]));
    }

    [TestMethod]
    public void Sequential_EmptyInputStillClearsItsDeclaredFields()
    {
        var first = CreateInput("Empty");
        var second = CreateInput("Populated");
        var passed = new Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>>
        {
            [first] = [FlowBlockOut.CreateEmptyResult()],
            [second] = [Output(second.Fields[0], "value")]
        };

        var rows = FlowBlockDatasetSelectorFactory.Create(passed, Assignments(first, second)).GetResults();

        Assert.AreEqual(1, rows.Count);
        Assert.IsNull(rows[0].FieldValueMappings.Single(mapping => mapping.Field == first.Fields[0]).Value);
        Assert.AreEqual("value", rows[0].FieldValueMappings.Single(mapping => mapping.Field == second.Fields[0]).Value);
    }

    [TestMethod]
    public void Sequential_PreservesSharedAncestorsWithoutRestoringInactiveInputsOrMutatingSources()
    {
        var first = CreateInput("First");
        var second = CreateInput("Second");
        var ancestor = new FieldElement { Name = "Workbook" };
        var output = Output(second.Fields[0], "active");
        var original = output.Results[0].FieldValueMappings[0];
        original.PrecedingFieldValues = new()
        {
            [ancestor] = "shared.xlsx",
            [first.Fields[0]] = "stale"
        };
        var passed = new Dictionary<BaseFlowBlock, HashSet<FlowBlockOut>> { [second] = [output] };

        var row = FlowBlockDatasetSelectorFactory.Create(passed, Assignments(first, second)).GetResults().Single();
        var active = row.FieldValueMappings.Single(mapping => mapping.Field == second.Fields[0]);

        Assert.AreEqual("shared.xlsx", active.PrecedingFieldValues[ancestor]);
        Assert.IsFalse(active.PrecedingFieldValues.ContainsKey(first.Fields[0]));
        Assert.IsNull(row.FieldValueMappings.Single(mapping => mapping.Field == first.Fields[0]).Value);
        Assert.AreEqual("stale", original.PrecedingFieldValues[first.Fields[0]]);
    }

    [TestMethod]
    public void Factory_RejectsSequentialMixedWithOtherInputBehaviors()
    {
        var first = CreateInput("First");
        var second = CreateInput("Second");
        var assignments = Assignments(first, second);
        assignments[1].Behavior = InputBehavior.Cross;

        Assert.ThrowsExactly<InvalidOperationException>(() => FlowBlockDatasetSelectorFactory.Create([], assignments));
    }

    private static TableReaderFlowBlock CreateInput(string name)
    {
        var input = new TableReaderFlowBlock { Name = name };
        input.MappingEntries.Add(new TableSelectorMappingEntry
        {
            ColumnName = "Value",
            Field = new FieldElement { Name = "Value", Source = input }
        });
        return input;
    }

    private static FlowBlockOut Output(FieldElement field, params string[] values) => new()
    {
        Results = values.Select(value => new FlowBlockOutDataset
        {
            FieldValueMappings = [new() { Field = field, Value = value, PrecedingFieldValues = [] }]
        }).ToList()
    };

    private static List<InputBehaviorAssignment> Assignments(params BaseFlowBlock[] inputs) => inputs
        .Select(input => new InputBehaviorAssignment { FlowBlock = input, Behavior = InputBehavior.Sequential })
        .ToList();

    private static string[] Values(List<FlowBlockOutDataset> rows, FieldElement field) => rows
        .Select(row => row.FieldValueMappings.Single(mapping => mapping.Field == field).Value)
        .ToArray();
}

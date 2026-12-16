using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components.Modifier;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.Json;
using FlowBlox.Core.Models.FlowBlocks.Logic;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.FlowBlocks.Execution;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public class SearchFilterExecutionTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow("""{"all":["Amazon"],"any":[],"exclude":[],"matchAll":false}""", "TEXT \"Amazon\"")]
    [DataRow("""{"all":["invoice","receipt"],"any":["shop","store"],"exclude":["spam"],"matchAll":false}""", "TEXT \"invoice\" TEXT \"receipt\" (OR TEXT \"shop\" TEXT \"store\") NOT TEXT \"spam\"")]
    [DataRow("""{"all":[],"any":[],"exclude":[],"matchAll":true}""", "ALL")]
    [DataRow("""[{"all":["Amazon"],"any":[],"exclude":[],"matchAll":false},{"all":[],"any":["invoice"],"exclude":[],"matchAll":false},{"all":[],"any":[],"exclude":[],"matchAll":true}]""", "TEXT \"Amazon\"|(TEXT \"invoice\")|ALL")]
    public void SearchFilterJoinsNestedCollectorsBeforeConsumer(string plan, string expected)
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var filter = CreateFlowBlock<JPathSelectorFlowBlock>(start);
        filter.Name = "GenerateSearchFilter";
        filter.ResultField.Name = "FilterPlan";
        filter.JsonContent = plan;
        filter.Path = "$";

        var matchAll = CreateSelector(filter, filter, "ReadMatchAll", "$.matchAll");
        matchAll.ExecutionIndex = 0;
        var all = CreateSelector(matchAll, filter, "ReadAllTerms", "$.all");
        AddTextModifier(all, "TEXT");
        var joinAll = CreateCollector(all, "JoinAllTerms", "AllCriteria", " ");
        joinAll.AssociatedIterationContext = matchAll;

        var chooseAll = CreateFlowBlock<DecisionFlowBlock>(joinAll);
        chooseAll.Name = "ChooseAllCriteria";
        chooseAll.ResultField.Name = "AllCriteria";
        chooseAll.FallbackValue = joinAll.ResultField.FullyQualifiedName;
        chooseAll.Decisions.Add(new FieldComparisonCondition
        {
            FieldElement = matchAll.ResultField,
            Operator = ComparisonOperator.Equals,
            Value = "True",
            OutputValue = "ALL"
        });
        var any = CreateSelector(filter, filter, "ReadAnyTerms", "$.any");
        any.ExecutionIndex = 1;
        AddTextModifier(any, "TEXT");
        var joinAny = CreateCollector(any, "JoinAnyTerms", "AnyCriteria", " OR ");
        joinAny.AssociatedIterationContext = filter;
        joinAny.ResultField.Modifiers.Add(new RegexReplaceModifier
        {
            Search = "(TEXT \"(?:\\\\.|[^\"\\\\])*\")\\s+OR\\s+",
            Replace = "OR $1 "
        });
        joinAny.ResultField.Modifiers.Add(new RegexReplaceModifier
        {
            Search = @"\A(.+)\z",
            Replace = "($1)"
        });

        var exclude = CreateSelector(filter, filter, "ReadExcludeTerms", "$.exclude");
        exclude.ExecutionIndex = 2;
        AddTextModifier(exclude, "NOT TEXT");
        var joinExclude = CreateCollector(exclude, "JoinExcludeTerms", "ExcludeCriteria", " ");

        var join = CreateFlowBlock<JoinFlowBlock>(chooseAll);
        join.Name = "JoinSearchCriteria";
        join.ResultField.Name = "SearchExpression";
        join.ReferencedFlowBlocks.Add(joinAny);
        join.ReferencedFlowBlocks.Add(joinExclude);
        join.Separator = " ";
        join.JoinedParameters.Add(chooseAll.ResultField);
        join.JoinedParameters.Add(joinAny.ResultField);
        join.JoinedParameters.Add(joinExclude.ResultField);
        join.AutomaticInputBehaviorAssignment = false;
        foreach (var assignment in join.InputBehaviorAssignments)
            assignment.Behavior = InputBehavior.First;

        var fetch = CreateFlowBlock<FormatFlowBlock>(join);
        fetch.Name = "Fetch";
        fetch.FormatExpression = join.ResultField.FullyQualifiedName;
        fetch.RequiredFields.Add(join.ResultField);
        var collectedFilters = CreateCollector(fetch, "CollectedFilters", "Filters", "|");
        collectedFilters.AssociatedIterationContext = start;

        var execution = CreateRuntimeExecuteAndCaptureInvocationOrder(project);

        Assert.AreEqual(expected, collectedFilters.ResultField.StringValue);
        Assert.HasCount(1, fetch.GridElementResult.Results);
        Assert.AreSame(filter, join.IterationContext);
        Assert.IsTrue(execution.InvocationOrder.IndexOf("JoinExcludeTerms") < execution.InvocationOrder.IndexOf("JoinSearchCriteria"));
        Assert.HasCount(expected.Split('|').Length, execution.InvocationOrder.Where(name => name == "JoinSearchCriteria").ToList());
        Assert.HasCount(expected.Split('|').Length, execution.InvocationOrder.Where(name => name == "Fetch").ToList());
    }

    private JPathSelectorFlowBlock CreateSelector(
        BaseFlowBlock predecessor,
        BaseSingleResultFlowBlock filter,
        string name,
        string path)
    {
        var selector = CreateFlowBlock<JPathSelectorFlowBlock>(predecessor);
        selector.Name = name;
        selector.JsonContent = filter.ResultField.FullyQualifiedName;
        selector.Path = path;
        selector.ResultField.Name = "Criterion";
        return selector;
    }

    private JoinCollectorFlowBlock CreateCollector(
        BaseSingleResultFlowBlock predecessor,
        string name,
        string fieldName,
        string separator)
    {
        var collector = CreateFlowBlock<JoinCollectorFlowBlock>(predecessor);
        collector.Name = name;
        collector.ResultField.Name = fieldName;
        collector.Separator = separator;
        collector.JoinedParameters.Add(predecessor.ResultField);
        return collector;
    }

    private static void AddTextModifier(JPathSelectorFlowBlock selector, string operation)
    {
        selector.ResultField.Modifiers.Add(new ReplaceModifier
        {
            Search = "\\",
            Replace = "\\\\"
        });
        selector.ResultField.Modifiers.Add(new ReplaceModifier
        {
            Search = "\"",
            Replace = "\\\""
        });
        selector.ResultField.Modifiers.Add(new RegexReplaceModifier
        {
            Search = @"\A(.+)\z",
            Replace = operation + " \"$1\""
        });
    }
}

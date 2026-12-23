using FlowBlox.Core.Models.Components.Knowledge.PassageReduction;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Test.Runtime;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class RepeatedPassageReducerTests
{
    private const string Separator = "\n=== Source ===\n";
    private const string Header = "Repeated header that identifies the structure of the original source.";
    private const string Template = "For all standard requests the same general instructions apply.";
    private const string LocalRepeat = "This text repeats inside only one source and does not qualify.";
    private const string ShortRepeat = "Same footer.";

    [TestMethod]
    public void Filter_RemovesCommonPassageOncePerOccurrenceAndPreservesSourceBoundaries()
    {
        var sources = CreateSources();
        var observed = new List<string>();
        var result = Apply(sources, passage =>
        {
            observed.Add(passage);
            return 0.01;
        });

        var expected = sources.Select(source => source.Replace(Template + "\n", "", StringComparison.Ordinal));
        Assert.AreEqual(string.Join(Separator, expected), result);
        Assert.AreEqual(1, observed.Count(passage => passage.Trim() == Template));
        Assert.IsFalse(observed.Any(passage => passage.Trim() == Header || passage.Trim() == LocalRepeat));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void Filter_KeepsPassageWhenItOrItsNeighboringContextIsRelevant(bool matchesOnItsOwn)
    {
        var sources = CreateSources();
        var result = Apply(sources, passage =>
        {
            var relevant = matchesOnItsOwn ? passage.Trim() == Template
                : passage.Contains("Distinct evidence for source 2.", StringComparison.Ordinal);
            return relevant ? 0.9 : 0.01;
        });

        Assert.AreEqual(string.Join(Separator, sources), result);
    }

    [TestMethod]
    public void Filter_KeepsPassageWhenTheFullContextCannotBeScored()
    {
        var sources = CreateSources();
        var input = string.Join(Separator, sources);
        var contextChecks = 0;
        var result = Apply(sources, text =>
        {
            if (text.Trim() == Template)
                return 0.01;

            contextChecks++;
            return text.Length > Template.Length + 75 ? null : 0.01;
        });

        Assert.AreEqual(1, contextChecks);
        Assert.AreEqual(input, result);
    }

    [TestMethod]
    public void Filter_CanRemoveAnIrrelevantLineInsideARetainedPassage()
    {
        const string evidence = "This repeated line is relevant evidence that must remain in every source.";
        const string combined = evidence + "\n" + Template;
        var sources = Enumerable.Range(0, 5)
            .Select(index => $"{Header}\nDistinct evidence for source {index}.\n{combined}\n")
            .ToArray();
        var scored = new List<string>();
        var reducer = new RepeatedPassageReducer
        {
            MinimumPassageBudgetShare = 0.25,
            MaximumRemovedBudgetShare = 1
        };
        var result = Reduce(reducer, sources, 800, passage =>
        {
            var candidate = passage.Trim();
            scored.Add(candidate);
            return candidate == combined || candidate == evidence ? 0.9 : 0.01;
        });

        Assert.Contains(combined, scored);
        Assert.Contains(Template, scored);
        var expected = sources.Select(source => source.Replace(Template + "\n", "", StringComparison.Ordinal));
        Assert.AreEqual(string.Join(Separator, expected), result);
    }

    [TestMethod]
    [DataRow(0, false)]
    [DataRow(250, true)]
    public void Filter_FindsCommonWordsInSingleLineSourcesWithoutReflowingTheText(int maximumMatchLineLength, bool removePassage)
    {
        var shared = string.Concat(Enumerable.Repeat("common ", 35)) + "word ";
        var sources = Enumerable.Range(0, 5)
            .Select(index => $"{Header}\n{new string((char)('a' + index), 249)} {shared}Evidence {index}.")
            .ToArray();
        var reducer = new RepeatedPassageReducer
        {
            MaximumMatchLineLength = maximumMatchLineLength,
            MinimumPassageBudgetShare = 0.1,
            MaximumRemovedBudgetShare = 1
        };

        var result = Reduce(reducer, sources, 5000, _ => 0.01);

        var expected = string.Join(Separator, sources);
        if (removePassage)
            expected = expected.Replace(shared, string.Empty, StringComparison.Ordinal);
        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    [DataRow(-1, false)]
    [DataRow(0, true)]
    public void Filter_AppliesTheInputBasedRemovalLimitToAllOccurrences(int budgetOffset, bool removePassage)
    {
        var sources = CreateSources();
        var input = string.Join(Separator, sources);
        var repeatedLine = Template + "\n";
        var removalCharacters = repeatedLine.Length * sources.Length;
        var budgetShare = (removalCharacters + budgetOffset + 0.5) / input.Length;
        var result = Apply(sources, _ => removePassage
            ? 0.01
            : throw new AssertFailedException("A block over the removal limit should not be scored."), budgetShare);

        var expected = removePassage ? input.Replace(repeatedLine, string.Empty, StringComparison.Ordinal) : input;
        Assert.AreEqual(expected, result);
    }

    [TestMethod]
    [DataRow(0.61, true)]
    [DataRow(0.60, false)]
    [DataRow(0.59, false)]
    [DataRow(null, true)]
    public void ContextContribution_OnlyRemovesPassageWhenNoSourceBenefits(double? withLastPassage, bool keepPassage)
    {
        var sources = CreateSources();
        var input = string.Join(Separator, sources);
        var reducer = new ContextContributionPassageReducer { MinimumPassageBudgetShare = 0.075 };
        var result = Reduce(reducer, sources, 4000, passage =>
        {
            var containsTemplate = passage.Contains(Template, StringComparison.Ordinal);
            var isLastSource = passage.Contains("Distinct evidence for source 4.", StringComparison.Ordinal);
            if (isLastSource && containsTemplate)
                return withLastPassage;

            return 0.60;
        });

        Assert.AreEqual(keepPassage ? input : input.Replace(Template + "\n", "", StringComparison.Ordinal), result);
    }

    private static string[] CreateSources() =>
        Enumerable.Range(0, 5).Select(index =>
        {
            var repeatingInsideOneSource = index == 0 ? string.Concat(Enumerable.Repeat(LocalRepeat + "\n", 5)) : "";
            return $"{Header}\nDistinct evidence for source {index}.\n{Template}\n{repeatingInsideOneSource}{ShortRepeat}";
        }).ToArray();

    private static string Apply(string[] sources, Func<string, double?> score, double maximumRemovedBudgetShare = 1) =>
        Reduce(new RepeatedPassageReducer { MaximumRemovedBudgetShare = maximumRemovedBudgetShare }, sources, 320, score);

    private static string Reduce(RepeatedPassageReducerBase reducer, string[] sources, int targetCharacters, Func<string, double?> score)
    {
        var configuration = new ContextSelectionConfiguration
        {
            Text = string.Join(Separator, sources),
            SourceSeparator = Separator,
            SourceHeaderLines = 1,
            TargetCharacters = targetCharacters
        };
        configuration.PassageScoreRequested += (_, args) => args.Score = score(args.Passage);
        var project = new FlowBloxProject();
        project.FlowBloxRegistry.RegisterFlowBlock(new StartFlowBlock { Name = "Start" });
        using var registry = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        using var runtime = new FlowBloxUnitTestRuntime(project);
        return reducer.Reduce(configuration, runtime);
    }
}

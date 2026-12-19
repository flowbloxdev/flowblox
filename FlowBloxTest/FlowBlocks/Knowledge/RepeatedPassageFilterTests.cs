using FlowBlox.Core.Util.Knowledge;
using FlowBlox.Core.Util.LocalAI.Master;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class RepeatedPassageFilterTests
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
    public void Filter_CanRemoveAnIrrelevantLineInsideARetainedPassage()
    {
        const string evidence = "This repeated line is relevant evidence that must remain in every source.";
        const string combined = evidence + "\n" + Template;
        var sources = Enumerable.Range(0, 5)
            .Select(index => $"{Header}\nDistinct evidence for source {index}.\n{combined}\n")
            .ToArray();
        var scored = new List<string>();
        var options = new ContextSelectionOptions
        {
            SourceSeparator = Separator,
            SourceHeaderLines = 1,
            TargetCharacters = 800,
            RepeatedPassages = new RepeatedPassageOptions
            {
                MinimumPassageBudgetShare = 0.25,
                MaximumRemovedBudgetShare = 1
            }
        };
        var result = RepeatedPassageFilter.Apply(string.Join(Separator, sources), options, passage =>
        {
            var candidate = passage.Trim();
            scored.Add(candidate);
            return candidate == combined || candidate == evidence ? 0.9 : 0.01;
        }, new OnnxInferenceContext(default, (_, _) => { }));

        Assert.Contains(combined, scored);
        Assert.Contains(Template, scored);
        var expected = sources.Select(source => source.Replace(Template + "\n", "", StringComparison.Ordinal));
        Assert.AreEqual(string.Join(Separator, expected), result);
    }

    [TestMethod]
    public void Filter_SkipsAnEntireBlockWhenItsOccurrencesExceedTheRemovalBudget()
    {
        var sources = CreateSources();
        var result = Apply(sources, _ => throw new AssertFailedException("The block exceeds the budget."),
            maximumRemovedBudgetShare: 0.25);

        Assert.AreEqual(string.Join(Separator, sources), result);
    }

    private static string[] CreateSources() =>
        Enumerable.Range(0, 5).Select(index =>
        {
            var repeatingInsideOneSource = index == 0 ? string.Concat(Enumerable.Repeat(LocalRepeat + "\n", 5)) : "";
            return $"{Header}\nDistinct evidence for source {index}.\n{Template}\n{repeatingInsideOneSource}{ShortRepeat}";
        }).ToArray();

    private static string Apply(string[] sources, Func<string, double?> score, double maximumRemovedBudgetShare = 1)
    {
        var options = new ContextSelectionOptions
        {
            SourceSeparator = Separator,
            SourceHeaderLines = 1,
            TargetCharacters = 320,
            RepeatedPassages = new RepeatedPassageOptions { MaximumRemovedBudgetShare = maximumRemovedBudgetShare }
        };
        return RepeatedPassageFilter.Apply(string.Join(Separator, sources), options, score,
            new OnnxInferenceContext(default, (_, _) => { }));
    }
}

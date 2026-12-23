using FlowBlox.Core.Models.Components.Knowledge.VectorStores;
using FlowBlox.Core.Util.Knowledge.Retrieval;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class KnowledgeContextRetrievalTests
{
    [TestMethod]
    public void ExpandsBothSidesOfMatchAndRemovesOnlyConfiguredOverlap()
    {
        var chunks = new[]
        {
            Chunk("manual", 0, "Function RegisterPERSON: key ABCD", 0.1, false),
            Chunk("manual", 1, "ABCD; BIRTHDATE required EFGH", 0.9),
            Chunk("manual", 2, "EFGH; COUNTRY required; end.", 0.1, false),
            Chunk("other", 2, "SECRET FROM OTHER DOCUMENT", 0.1, false)
        };

        var passage = KnowledgeContextRetrieval.Search(chunks, "RegisterPERSON", 1, KnowledgeContextMode.Balanced, 4, default).Single();

        Assert.AreEqual("Function RegisterPERSON: key ABCD; BIRTHDATE required EFGH; COUNTRY required; end.", passage.Text);
        Assert.AreEqual(0, passage.FirstIndex);
        Assert.AreEqual(2, passage.LastIndex);
        Assert.AreEqual(1, passage.Match.Index);
    }

    [TestMethod]
    public void RepeatedTextBeyondOverlapRemainsPresent()
    {
        var chunks = new[]
        {
            Chunk("manual", 0, new string('x', 64), 0.1, false),
            Chunk("manual", 1, new string('x', 64), 0.9)
        };

        var passage = KnowledgeContextRetrieval.Search(chunks, "unknown", 1, KnowledgeContextMode.Balanced, 8, default).Single();

        Assert.AreEqual(new string('x', 120), passage.Text);
    }

    [TestMethod]
    public void ContextStopsAtIndexGapsAndDeduplicatesOverlappingCandidates()
    {
        var chunks = new[]
        {
            Chunk("manual", 0, "RegisterPERSON definition.", 0.9),
            Chunk("manual", 1, "Country and birthdate are required.", 0.8),
            Chunk("manual", 4, "Independent chapter.", 0.7)
        };

        var passages = KnowledgeContextRetrieval.Search(chunks, "RegisterPERSON", 8, KnowledgeContextMode.Balanced, 0, default);

        Assert.AreEqual(2, passages.Count);
        Assert.AreEqual(1, passages[0].LastIndex);
        Assert.AreEqual("Independent chapter.", passages[1].Text);
    }

    [TestMethod]
    public void DomainTermsPromoteRelevantSourceOverGenericXmlSimilarity()
    {
        var chunks = new[]
        {
            Chunk("ui-manual", 0, "Example XML properties and buttons in the designer.", 0.95),
            Chunk("transfer-manual", 0, "MemberInfo transfers a person to the register.", 0.65),
            Chunk("transfer-manual", 1, "RegisterPERSON XML uses COUNTRY and BIRTHDATE.", 0.60)
        };

        var passages = KnowledgeContextRetrieval.Search(chunks, "Create XML for Member-Info PERSON", 1, KnowledgeContextMode.Balanced, 0, default);

        Assert.AreEqual("transfer-manual", passages.Single().Match.SourceId);
        StringAssert.Contains(passages[0].Text, "COUNTRY and BIRTHDATE");
    }

    [TestMethod]
    public void HybridSearchDropsWeakSourcesAndKeepsNeighborsOfTheWinningPassage()
    {
        var chunks = new[]
        {
            Chunk("manual", 0, "Request format: <RegisterDevice>", 0.1, false),
            Chunk("manual", 1, "<SerialNumber>value</SerialNumber>", 0.8),
            Chunk("manual", 2, "<Location>value</Location></RegisterDevice>", 0.1, false),
            Chunk("pricing", 0, "Discover service pricing and device offers.", 0.75),
            Chunk("designer", 0, "Use the designer to enter XML properties.", 0.72)
        };

        var result = KnowledgeContextRetrieval.Search(
            chunks, "RegisterDevice request XML format", 100, KnowledgeContextMode.Balanced, 0, default);

        var passage = result.Single();
        Assert.AreEqual("manual", passage.Match.SourceId);
        StringAssert.Contains(passage.Text, "<RegisterDevice>");
        StringAssert.Contains(passage.Text, "</RegisterDevice>");
    }

    [TestMethod]
    public void HybridSearchKeepsIndependentSourcesForTwoNamedSubjects()
    {
        var chunks = new[]
        {
            Chunk("north", 0, "Northline calibration interval: 30 days.", 0.62),
            Chunk("south", 0, "Southline calibration interval: 60 days.", 0.52),
            Chunk("other", 0, "How to complete and submit the calibration form.", 0.66)
        };

        var result = KnowledgeContextRetrieval.Search(
            chunks, "Calibration interval for Northline and Southline", 8, KnowledgeContextMode.Balanced, 0, default);

        CollectionAssert.AreEquivalent(new[] { "north", "south" }, result.Select(passage => passage.Match.SourceId).ToArray());
    }

    [TestMethod]
    public void HybridSearchKeepsShortUnicodeTermsInContent()
    {
        var chunks = new[]
        {
            Chunk("delivery", 0, "納期は三日です。", 0.6),
            Chunk("catalog", 0, "Product catalog and order details.", 0.8)
        };

        var result = KnowledgeContextRetrieval.Search(chunks, "納期", 8, KnowledgeContextMode.Balanced, 0, default);

        Assert.AreEqual("delivery", result.Single().Match.SourceId);
    }

    [TestMethod]
    public void CompactModeLimitsNeighborsWithoutTruncatingMatchedChunk()
    {
        var chunks = new[]
        {
            Chunk("manual", 0, new string('a', 1500), 0.1, false),
            Chunk("manual", 1, new string('b', 1500), 0.9),
            Chunk("manual", 2, new string('c', 1500), 0.1, false)
        };

        var compact = KnowledgeContextRetrieval.Search(chunks, "unknown", 1, KnowledgeContextMode.Compact, 0, default).Single();
        var detailed = KnowledgeContextRetrieval.Search(chunks, "unknown", 1, KnowledgeContextMode.Detailed, 0, default).Single();

        Assert.AreEqual(new string('b', 1500), compact.Text);
        Assert.AreEqual(4500, detailed.Text.Length);
    }

    [TestMethod]
    public void TotalBudgetPreservesWholePassagesAndDoesNotFillTopK()
    {
        var chunks = new[]
        {
            Chunk("first", 0, new string('a', 1500), 0.9),
            Chunk("second", 0, new string('b', 1500), 0.8),
            Chunk("third", 0, new string('c', 1500), 0.7)
        };

        var passages = KnowledgeContextRetrieval.Search(chunks, "unknown", 8, KnowledgeContextMode.Balanced, 0, default, 3000);

        Assert.AreEqual(2, passages.Count);
        Assert.AreEqual(3000, passages.Sum(passage => passage.Text.Length));
        Assert.AreEqual("first", passages[0].Match.SourceId);
        Assert.AreEqual("second", passages[1].Match.SourceId);
    }

    private static KnowledgeSearchChunk Chunk(string source, int index, string text, double similarity, bool candidate = true)
    {
        return new KnowledgeSearchChunk
        {
            SourceId = source,
            Title = source,
            Index = index,
            Text = text,
            Similarity = similarity,
            IsCandidate = candidate
        };
    }
}

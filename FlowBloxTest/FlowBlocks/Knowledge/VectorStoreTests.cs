using FlowBlox.Core.Models.Components.Knowledge.VectorStores;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class VectorStoreTests
{
    private string _directory = null!;
    private VectorStore _store = null!;
    private StubEmbeddingProvider _embeddings = null!;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FlowBloxVectors", Guid.NewGuid().ToString("N"));
        _store = new VectorStore
        {
            DatabasePath = Path.Combine(_directory, "nested", "knowledge.sqlite"),
            ChunkSize = 64,
            ChunkOverlap = 8
        };
        _embeddings = new StubEmbeddingProvider { ApiKey = "test-key", Model = "test-model" };
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(_directory))
            Directory.Delete(_directory, true);
    }

    [TestMethod]
    public async Task IndexedSourceListingExcludesOtherCollectionsAndProfiles()
    {
        await _store.UpsertAsync("current", "Title", "TBS current", _embeddings, default);
        var other = new VectorStore
        {
            DatabasePath = _store.DatabasePath,
            Collection = "other",
            ChunkSize = 64,
            ChunkOverlap = 8
        };
        await other.UpsertAsync("other", "Title", "TBS other", _embeddings, default);
        Assert.AreEqual("current", _store.GetSources(_embeddings).Rows.Cast<System.Data.DataRow>().Single()["SourceId"]);
        _embeddings.Model = "changed-model";
        Assert.AreEqual(0, _store.GetSources(_embeddings).Rows.Count);
    }

    [TestMethod]
    public async Task VectorTableUsesMappedActiveSourcesAndEmptyFilterAllowsNone()
    {
        await _store.UpsertAsync("active", "Title", "TBS active", _embeddings, default);
        await _store.UpsertAsync("removed", "Title", "TBS stale", _embeddings, default);
        var field = new FlowBlox.Core.Models.Components.FieldElement(FlowBlox.Core.Enums.FieldTypes.Text)
        {
            StringValue = "DocumentKey\nactive\n"
        };
        var filter = new FlowBlox.Core.Models.Components.IO.CsvTable
        {
            Separator = ";",
            UseHeader = true,
            DataSource = new FlowBlox.Core.Models.Components.IO.MemoryObject { Field = field, FileName = "sources.csv" }
        };
        var search = new VectorTable
        {
            Store = _store,
            Embeddings = _embeddings,
            Question = "TBS",
            SourceFilter = filter,
            SourceIdColumn = "DocumentKey"
        };
        Assert.AreEqual("active", search.Read().Rows.Cast<System.Data.DataRow>().Single()["SourceId"]);
        field.StringValue = "DocumentKey\n";
        Assert.AreEqual(0, search.Read().Rows.Count);
    }

    [TestMethod]
    public async Task UnchangedSourceReusesPersistedEmbeddingsAcrossInstances()
    {
        Assert.IsTrue(await _store.UpsertAsync("source", "Title", "TBS production", _embeddings, default));
        var reopened = new VectorStore { DatabasePath = _store.DatabasePath, ChunkSize = 64, ChunkOverlap = 8 };
        Assert.IsFalse(await reopened.UpsertAsync("source", "Title", "TBS production", _embeddings, default));
        Assert.AreEqual(1, _embeddings.Calls.Count);
        Assert.AreEqual("TBS production", reopened.Search([1, 0], _embeddings, 1).Rows[0]["Text"]);
    }

    [TestMethod]
    public async Task ShortenedSourceReplacesOldChunksWithoutDuplicates()
    {
        await _store.UpsertAsync("source", "Title", new string('x', 180), _embeddings, default);
        await _store.UpsertAsync("source", "Title", "TBS new server", _embeddings, default);
        var matches = _store.Search([1, 0], _embeddings, 100);
        Assert.AreEqual(1, matches.Rows.Count);
        Assert.AreEqual("TBS new server", matches.Rows[0]["Text"]);
    }

    [TestMethod]
    public async Task FailedEmbeddingKeepsPreviousSourceRevision()
    {
        await _store.UpsertAsync("source", "Title", "TBS original", _embeddings, default);
        _embeddings.FailNext = true;
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => _store.UpsertAsync("source", "Title", "replacement", _embeddings, default));
        Assert.AreEqual("TBS original", _store.Search([1, 0], _embeddings, 1).Rows[0]["Text"]);
    }

    [TestMethod]
    public async Task ChangedEmbeddingModelReindexesUnchangedContent()
    {
        await _store.UpsertAsync("source", "Title", "TBS server", _embeddings, default);
        _embeddings.Model = "new-model";
        Assert.AreEqual(0, _store.Search([1, 0], _embeddings, 1).Rows.Count);
        Assert.IsTrue(await _store.UpsertAsync("source", "Title", "TBS server", _embeddings, default));
        Assert.AreEqual(2, _embeddings.Calls.Count);
    }

    [TestMethod]
    public async Task SearchRanksSemanticallyAndExcludesSourcesRemovedFromCurrentList()
    {
        await _store.UpsertAsync("old", "Old", "TBS stale server", _embeddings, default);
        await _store.UpsertAsync("current", "Current", "TBS prod server", _embeddings, default);
        await _store.UpsertAsync("other", "Other", "Weather forecast", _embeddings, default);
        var matches = _store.Search([1, 0], _embeddings, 1, new HashSet<string> { "current", "other" });
        Assert.AreEqual(1, matches.Rows.Count);
        Assert.AreEqual("current", matches.Rows[0]["SourceId"]);
        Assert.AreEqual(1d, (double)matches.Rows[0]["Score"], 0.00001);
    }

    [TestMethod]
    public async Task EmptyRevisionRemovesPreviouslyIndexedChunks()
    {
        await _store.UpsertAsync("source", "Title", "TBS server", _embeddings, default);
        await _store.UpsertAsync("source", "Title", string.Empty, _embeddings, default);
        Assert.AreEqual(0, _store.Search([1, 0], _embeddings, 1).Rows.Count);
    }

    [TestMethod]
    public async Task ExpandedRetrievalReusesIndexAndRespectsSourceFilterAndCurrentProfile()
    {
        var content = "TBS RegisterPERSON parameters: " + new string('x', 80) + " COUNTRY and BIRTHDATE required.";
        await _store.UpsertAsync("allowed", "Transfer", content, _embeddings, default);
        await _store.UpsertAsync("excluded", "Private", "TBS excluded source", _embeddings, default);
        var embeddingCalls = _embeddings.Calls.Count;

        var results = _store.Search(
            [1, 0], _embeddings, 8, new HashSet<string> { "allowed" }, default,
            "RegisterPERSON", KnowledgeContextMode.Balanced);

        Assert.AreEqual(1, results.Rows.Count);
        Assert.AreEqual(content, results.Rows[0]["Text"]);
        Assert.AreEqual(embeddingCalls, _embeddings.Calls.Count);
        _embeddings.Model = "other-profile";
        Assert.AreEqual(0, _store.Search(
            [1, 0], _embeddings, 8, null, default,
            "RegisterPERSON", KnowledgeContextMode.Detailed).Rows.Count);
    }

    [TestMethod]
    [DataRow("Which records are in the folder `Skyline`?")]
    [DataRow("Show me Skyline records.")]
    public async Task HybridSearchRanksSourceIdentifiersAndTitlesAcrossSourceTypes(string question)
    {
        const string fileSource = @"C:\work\skyline\notes.txt";
        const string webSource = "https://example.test/skyline/guide";
        const string titledSource = "https://example.test/reference";
        const string content = "TBS calibration procedure";
        await _store.UpsertAsync(fileSource, "Lab notes", content, _embeddings, default);
        await _store.UpsertAsync(webSource, "Lab guide", content, _embeddings, default);
        await _store.UpsertAsync(titledSource, "Skyline reference", content, _embeddings, default);
        await _store.UpsertAsync(@"C:\work\other\notes.txt", "Lab notes", content, _embeddings, default);

        var matches = _store.Search([1, 0], _embeddings, 8, question: question, contextMode: KnowledgeContextMode.Balanced)
            .Rows.Cast<System.Data.DataRow>().ToArray();

        CollectionAssert.AreEquivalent(
            new[] { fileSource, webSource, titledSource }, matches.Select(row => (string)row["SourceId"]).ToArray());
        Assert.IsTrue(matches.All(row => (string)row["Text"] == content));
    }

    [TestMethod]
    public async Task HybridSearchUsesRecipientFromContentWithoutSourceMetadata()
    {
        await _store.UpsertAsync("first", "Entry one", "TBS Empfänger: Juniper Logistics. Betrag: 30 EUR.", _embeddings, default);
        await _store.UpsertAsync("second", "Entry two", "TBS Empfänger: Juniper Logistics. Betrag: 50 EUR.", _embeddings, default);
        await _store.UpsertAsync("manual", "Handbook", "TBS Regeln zur Prüfung aller Dokumente und aller Einträge.", _embeddings, default);

        var matches = _store.Search([1, 0], _embeddings, 8,
            question: "Was ist die Gesamtsumme aller Rechnungen an Juniper Logistics?",
            contextMode: KnowledgeContextMode.Balanced);

        CollectionAssert.AreEquivalent(
            new[] { "first", "second" }, matches.Rows.Cast<System.Data.DataRow>().Select(row => (string)row["SourceId"]).ToArray());
    }

    [TestMethod]
    public async Task MinimumSimilarityCanReturnFewerMatchesWithoutDroppingLowScoringNeighbors()
    {
        var content = "TBS RegisterPERSON parameters: " + new string('x', 80) + " COUNTRY and BIRTHDATE required.";
        await _store.UpsertAsync("allowed", "Transfer", content, _embeddings, default);
        await _store.UpsertAsync("unrelated", "Weather", "Weather forecast", _embeddings, default);

        var matches = _store.Search([1, 0], _embeddings, 8, minimumSimilarity: 0.9);
        Assert.AreEqual(1, matches.Rows.Count);
        Assert.AreEqual("allowed", matches.Rows[0]["SourceId"]);

        var expanded = _store.Search(
            [1, 0], _embeddings, 8, question: "RegisterPERSON",
            contextMode: KnowledgeContextMode.Balanced, minimumSimilarity: 0.9);
        Assert.AreEqual(content, expanded.Rows[0]["Text"]);
        Assert.AreEqual(0, expanded.Rows[0]["FirstChunkIndex"]);
        Assert.AreEqual(2, expanded.Rows[0]["LastChunkIndex"]);
        Assert.AreEqual(0, _store.Search([0.5f, 0.5f], _embeddings, 8, minimumSimilarity: 0.9).Rows.Count);
    }

    [TestMethod]
    public async Task VectorTableAppliesConfiguredRelativeSourceCutoff()
    {
        await _store.UpsertAsync("manual", "Manual", "TBS relay calibration procedure", _embeddings, default);
        await _store.UpsertAsync("notes", "Notes", "TBS workshop collection", _embeddings, default);
        var table = new VectorTable
        {
            Store = _store,
            Embeddings = _embeddings,
            Question = "TBS relay calibration",
            ContextMode = KnowledgeContextMode.Balanced,
            MinimumRelativeSourceScore = 1
        };

        var strict = table.Read();
        table.MinimumRelativeSourceScore = 0;
        var unfiltered = table.Read();

        Assert.AreEqual("manual", strict.Rows.Cast<System.Data.DataRow>().Single()["SourceId"]);
        CollectionAssert.AreEquivalent(
            new[] { "manual", "notes" },
            unfiltered.Rows.Cast<System.Data.DataRow>().Select(row => (string)row["SourceId"]).ToArray());
    }
}

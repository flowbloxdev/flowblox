using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Projects;
using FlowBloxTest.FlowBlocks.Knowledge;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.Models.Project;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProjectSpaceStatusTests
{
    private string _directory = null!;
    private string ProjectFile => Path.Combine(_directory, "status.fbprj");

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FlowBloxStatusTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, true);

    [TestMethod]
    [DataRow(7L, false, ProjectRemoteComparisonState.Current)]
    [DataRow(7L, true, ProjectRemoteComparisonState.Current)]
    [DataRow(8L, false, ProjectRemoteComparisonState.RemoteChanges)]
    [DataRow(8L, true, ProjectRemoteComparisonState.Conflict)]
    [DataRow(6L, false, ProjectRemoteComparisonState.Unknown)]
    public async Task Status_ComparesSavedCheckpointsWithOneMetadataRequestAndNeverWritesFiles(
        long observed,
        bool ownChanges,
        ProjectRemoteComparisonState expected)
    {
        using var server = MetadataServer(observed);
        SaveBoundProject(server.BaseUrl, ownChanges);
        var files = Directory.GetFiles(_directory).ToDictionary(file => file, File.ReadAllBytes);

        var result = await Tools(server).StatusAsync(ProjectFile);

        Assert.AreEqual(expected, result.RemoteComparisonState);
        Assert.AreEqual(7L, result.BaselineRevision);
        Assert.AreEqual(observed, result.ObservedRevision);
        Assert.AreEqual(ownChanges ? ProjectSpaceContentState.LocalChanges : ProjectSpaceContentState.Saved, result.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectSaveState.Saved, result.LocalSaveState);
        Assert.IsTrue(result.RemoteCheckSucceeded);
        Assert.HasCount(1, server.Requests);
        StringAssert.StartsWith(server.Requests[0].Path, "/project.php?guid=");
        Assert.AreEqual("GET", server.Requests[0].Method);
        Assert.AreEqual("Bearer status-test-token", server.Requests[0].Headers["Authorization"]);
        foreach (var file in files)
            CollectionAssert.AreEqual(file.Value, File.ReadAllBytes(file.Key));
    }

    [TestMethod]
    [DataRow("legacy")]
    [DataRow("project changed")]
    [DataRow("dependencies missing")]
    [DataRow("dependencies changed")]
    [DataRow("sidecar malformed")]
    public void LocalCheckpoint_UnverifiableFilesReturnUnknownWithoutThrowing(string scenario)
    {
        SaveBoundProject("https://status.flowblox.test/", false);
        var sidecar = Path.ChangeExtension(ProjectFile, ".fblocaldata");
        if (scenario == "legacy")
            File.WriteAllText(sidecar, "{}");
        else if (scenario == "project changed")
            File.AppendAllText(ProjectFile, " ");
        else if (scenario == "dependencies missing")
            File.Delete(Path.ChangeExtension(ProjectFile, ".fbdeps"));
        else if (scenario == "dependencies changed")
            File.WriteAllText(Path.ChangeExtension(ProjectFile, ".fbdeps"), "[] ");
        else
            File.WriteAllText(sidecar, "{");

        Assert.IsNull(ProjectStateService.ReadLocalComparison(ProjectFile));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task MissingBaselineRevision_StillReportsKnownSavedContentWithoutClaimingRemoteFreshness(bool ownChanges)
    {
        using var server = MetadataServer(8);
        SaveBoundProject(server.BaseUrl, ownChanges);
        var sidecar = Path.ChangeExtension(ProjectFile, ".fblocaldata");
        var data = JObject.Parse(File.ReadAllText(sidecar));
        data.Remove("BaselineRevision");
        File.WriteAllText(sidecar, data.ToString());

        var result = await Tools(server).StatusAsync(ProjectFile);

        Assert.AreEqual(ownChanges ? ProjectSpaceContentState.LocalChanges : ProjectSpaceContentState.Saved, result.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, result.RemoteComparisonState);
        Assert.IsNull(result.BaselineRevision);
        Assert.AreEqual(8L, result.ObservedRevision);
        Assert.IsNull(JObject.Parse(File.ReadAllText(sidecar))["BaselineRevision"]);
    }

    [TestMethod]
    public async Task LegacyStatus_RetainsUnknownDespiteAValidServerRevision()
    {
        using var server = MetadataServer(8);
        SaveBoundProject(server.BaseUrl, false);
        var sidecar = Path.ChangeExtension(ProjectFile, ".fblocaldata");
        var data = JObject.Parse(File.ReadAllText(sidecar));
        data.Remove("FingerprintFormat");
        data.Remove("BaselineRevision");
        File.WriteAllText(sidecar, data.ToString());

        var result = await Tools(server).StatusAsync(ProjectFile);

        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, result.RemoteComparisonState);
        Assert.AreEqual(ProjectSpaceContentState.Unknown, result.ProjectSpaceSaveState);
        Assert.IsNull(result.BaselineRevision);
        Assert.AreEqual(8L, result.ObservedRevision);
        Assert.IsTrue(result.RemoteCheckSucceeded);
        Assert.IsNull(JObject.Parse(File.ReadAllText(sidecar))["BaselineRevision"]);
    }

    [TestMethod]
    public async Task MetadataFailure_ReturnsUnknownAndStructuredFailureWithoutLosingBaseline()
    {
        using var server = new KnowledgeHttpServer(_ => new KnowledgeHttpResponse
        {
            Status = 403,
            Body = "{\"error\":\"Access denied\",\"errorCode\":\"PROJECT_ACCESS_DENIED\"}"
        });
        SaveBoundProject(server.BaseUrl, true);

        var result = await Tools(server).StatusAsync(ProjectFile);

        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, result.RemoteComparisonState);
        Assert.AreEqual(7L, result.BaselineRevision);
        Assert.IsFalse(result.RemoteCheckSucceeded);
        Assert.AreEqual("PROJECT_ACCESS_DENIED", result.ErrorCode);
        Assert.AreEqual(ProjectSpaceContentState.LocalChanges, result.ProjectSpaceSaveState);
    }

    [TestMethod]
    public async Task MissingServerRevision_IsUnknownWithoutTimestampFallback()
    {
        using var server = new KnowledgeHttpServer(_ => new KnowledgeHttpResponse
        {
            Body = "{\"UpdatedAt\":\"2026-12-01T10:00:00Z\"}"
        });
        SaveBoundProject(server.BaseUrl, false);

        var result = await Tools(server).StatusAsync(ProjectFile);

        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, result.RemoteComparisonState);
        Assert.IsNull(result.ObservedRevision);
        Assert.AreEqual(7L, result.BaselineRevision);
    }

    [TestMethod]
    public async Task StableStatus_DoesNotCompareAgainstMutableWorkingOrRequestContent()
    {
        using var server = MetadataServer(8);
        var project = SaveBoundProject(server.BaseUrl, false);
        project.ProjectSpaceVersion = 2;
        project.State.AcknowledgePublication(project.State.CapturePublishedFingerprint(), null, null);
        project.Save(ProjectFile);

        var result = await Tools(server).StatusAsync(ProjectFile);

        Assert.AreEqual(ProjectRemoteComparisonState.NotApplicable, result.RemoteComparisonState);
        Assert.AreEqual(2, result.ProjectSpaceVersion);
        Assert.IsNull(result.RemoteCheckSucceeded);
        Assert.IsEmpty(server.Requests);
    }

    [TestMethod]
    public async Task WrongEndpoint_RejectsComparisonBeforeSendingCredentials()
    {
        using var server = MetadataServer(8);
        SaveBoundProject("https://other.flowblox.test/", false);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => Tools(server).StatusAsync(ProjectFile));

        Assert.IsEmpty(server.Requests);
    }

    private FlowBloxProject SaveBoundProject(string endpoint, bool ownChanges)
    {
        var project = new FlowBloxProject
        {
            ProjectName = "Synthetic status fixture",
            ProjectDescription = "Original",
            ProjectSpaceGuid = Guid.NewGuid().ToString(),
            ProjectSpaceEndpointUri = endpoint
        };
        project.RefreshOrderedTopLevelCollectionsForSerialization();
        project.State.AcknowledgePublication(project.State.CapturePublishedFingerprint(), 7, null);
        if (ownChanges)
            project.ProjectDescription = "Unpublished";
        project.Save(ProjectFile);
        return project;
    }

    private static KnowledgeHttpServer MetadataServer(long revision) => new(_ => new KnowledgeHttpResponse
    {
        Body = JsonConvert.SerializeObject(new { Revision = revision, UpdatedAt = "2026-12-01T10:00:00Z" })
    });

    private static ProjectSpaceTools Tools(KnowledgeHttpServer server)
        => new(new FlowBloxWebApiService(server.BaseUrl), "status-test-token");
}

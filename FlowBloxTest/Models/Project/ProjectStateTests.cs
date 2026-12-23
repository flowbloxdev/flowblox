using System.Net;
using FlowBlox.Core.Actions;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Models;

namespace FlowBloxTest.Models.Project;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProjectStateTests
{
    private string _directory = null!;
    private string _previousInputDirectory = null!;
    private string FileName => Path.Combine(_directory, "working.fbprj");

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        var inputDirectory = FlowBlox.Core.Util.FlowBloxOptions.GetOptionInstance().GetOption(FlowBlox.Core.Constants.OptionsConstants.PathsInputDir);
        _previousInputDirectory = inputDirectory.PersistentValue;
        inputDirectory.PersistentValue = Path.Combine(_directory, "input");
    }

    [TestCleanup]
    public void Cleanup()
    {
        FlowBlox.Core.Util.FlowBloxOptions.GetOptionInstance().GetOption(FlowBlox.Core.Constants.OptionsConstants.PathsInputDir)
            .PersistentValue = _previousInputDirectory;
        Directory.Delete(_directory, true);
    }

    [TestMethod]
    public void LocalSaveAndReopen_RetainUnpublishedChangesAndOriginalRevision()
    {
        var project = BoundProject();
        project.Save(FileName);
        project.ProjectDescription = "Unpublished";
        project.State.NotifyChange();
        Assert.AreEqual(ProjectSaveState.Unsaved, project.State.LocalSaveState);
        project.Save(FileName);

        var reopened = FlowBloxProject.FromFile(FileName);
        Assert.AreEqual(ProjectSaveState.Saved, reopened.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.LocalChanges, reopened.State.ProjectSpaceSaveState);
        Assert.AreEqual(7L, reopened.State.BaselineRevision);
        reopened.State.Observe(8, DateTime.MinValue);
        Assert.AreEqual(ProjectRemoteComparisonState.Conflict, reopened.State.RemoteComparisonState);
        var persisted = ProjectStateService.ReadLocalComparison(FileName);
        Assert.AreNotEqual(persisted.ProjectSpaceFingerprint, persisted.LocalPublishedFingerprint);
    }

    [TestMethod]
    public async Task LegacyBaseline_RemainsUnknownAfterMetadataCheckWithoutThrowing()
    {
        var project = BoundProject();
        project.Save(FileName);
        var sidecar = Path.ChangeExtension(FileName, ".fblocaldata");
        var data = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(sidecar));
        data.Remove("BaselineRevision");
        data.Remove("FingerprintFormat");
        File.WriteAllText(sidecar, data.ToString());
        var legacy = FlowBloxProject.FromFile(FileName);
        using var api = new ProjectRevisionTestApi(new ProjectRevisionHttpHandler());

        await legacy.State.CheckRemoteAsync(api, "test");

        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, legacy.State.RemoteComparisonState);
        Assert.IsNull(legacy.State.BaselineRevision);
        Assert.AreEqual(8L, legacy.State.ObservedRevision);
    }

    [TestMethod]
    public void UndoRedoAndHistoryReset_CompareDestinationCheckpoints()
    {
        var project = BoundProject();
        project.Save(FileName);
        project.State.Observe(8, null);
        var history = new ProjectChangelist();
        history.Changed += (_, _) => project.State.NotifyChange(history.ChangeReason);
        var action = new FlowBloxPropertyChangeAction
        {
            Target = project,
            PropertyName = nameof(FlowBloxProject.ProjectDescription),
            OldValue = project.ProjectDescription,
            NewValue = "Own edits"
        };
        action.Invoke();
        history.AddChange(action);
        Assert.AreEqual(ProjectRemoteComparisonState.Conflict, project.State.RemoteComparisonState);
        project.Save(FileName);
        history.Undo();
        Assert.AreEqual(ProjectSaveState.Unsaved, project.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.Saved, project.State.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectRemoteComparisonState.RemoteChanges, project.State.RemoteComparisonState);
        history.Redo();
        Assert.AreEqual(ProjectSaveState.Saved, project.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.LocalChanges, project.State.ProjectSpaceSaveState);
        history.ClearChanges();
        Assert.AreEqual(ProjectSpaceContentState.LocalChanges, project.State.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectRemoteComparisonState.Conflict, project.State.RemoteComparisonState);
    }

    [TestMethod]
    public async Task Publication_AcknowledgesOnlySubmittedContentAndExactResponseRevision()
    {
        var project = BoundProject();
        var handler = new ProjectRevisionHttpHandler
        {
            Revision = 14,
            DuringUpload = () => project.ProjectDescription = "Edited during upload"
        };
        using var api = new ProjectRevisionTestApi(handler);
        var result = await project.SaveToProjectSpaceAsync(project.ProjectSpaceGuid, "test", api);
        Assert.IsTrue(result.Success);
        Assert.AreEqual(7L, handler.LastBody!.Value<long>("ExpectedRevision"));
        Assert.AreEqual(14L, project.State.BaselineRevision);
        Assert.AreEqual(ProjectSpaceContentState.LocalChanges, project.State.ProjectSpaceSaveState);
        project.ProjectDescription = "Original";
        project.State.NotifyChange();
        Assert.AreEqual(ProjectSpaceContentState.Saved, project.State.ProjectSpaceSaveState);
    }

    [TestMethod]
    public async Task Conflict_PreservesLocalFilesAndBaselineWithoutRetry()
    {
        var project = BoundProject();
        project.Save(FileName);
        var original = File.ReadAllBytes(FileName);
        project.ProjectDescription = "Own changes";
        project.State.NotifyChange();
        var handler = new ProjectRevisionHttpHandler { Status = HttpStatusCode.Conflict, Revision = 9 };
        using var api = new ProjectRevisionTestApi(handler);
        var response = await project.SaveToProjectSpaceAsync(project.ProjectSpaceGuid, "test", api);
        Assert.IsFalse(response.Success);
        Assert.AreEqual("PROJECT_REVISION_CONFLICT", response.ErrorCode);
        Assert.AreEqual(1, handler.Calls);
        Assert.AreEqual(7L, project.State.BaselineRevision);
        Assert.AreEqual(9L, project.State.ObservedRevision);
        Assert.AreEqual(ProjectRemoteComparisonState.Conflict, project.State.RemoteComparisonState);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(FileName));
    }

    [TestMethod]
    public async Task UnknownBaseline_IsNotReplacedByObservedRevisionOnSave()
    {
        var project = new FlowBloxProject
        {
            ProjectSpaceGuid = Guid.NewGuid().ToString(),
            ProjectSpaceEndpointUri = "https://revision.flowblox.test/"
        };
        project.State.Observe(9, null);
        var handler = new ProjectRevisionHttpHandler();
        using var api = new ProjectRevisionTestApi(handler);
        var result = await project.SaveToProjectSpaceAsync(project.ProjectSpaceGuid, "test", api);
        Assert.IsFalse(result.Success);
        Assert.AreEqual("PROJECT_REVISION_UNKNOWN", result.ErrorCode);
        Assert.AreEqual(0, handler.Calls);
        Assert.IsNull(project.State.BaselineRevision);
        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, project.State.RemoteComparisonState);
    }

    [TestMethod]
    public async Task RemoteCheck_CanceledSessionRejectsLateResponse()
    {
        var project = BoundProject();
        var handler = new ProjectRevisionHttpHandler
        {
            PendingResponse = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously)
        };
        using var api = new ProjectRevisionTestApi(handler);
        var pending = project.State.CheckRemoteAsync(api, "test");
        project.State.CancelCheck();
        project.State.Observe(8, null);
        handler.PendingResponse.SetResult(ProjectRevisionHttpHandler.Reply(99));
        await pending;
        Assert.AreEqual(8L, project.State.ObservedRevision);
        Assert.AreEqual(7L, project.State.BaselineRevision);
    }

    [TestMethod]
    public async Task RemoteCheck_ErrorRetainsObservationAndRetryRecovers()
    {
        var project = BoundProject();
        project.State.Observe(8, null);
        var handler = new ProjectRevisionHttpHandler { Status = HttpStatusCode.ServiceUnavailable };
        using var api = new ProjectRevisionTestApi(handler);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => project.State.CheckRemoteAsync(api, "test"));
        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, project.State.RemoteComparisonState);
        Assert.AreEqual(8L, project.State.ObservedRevision);
        handler.Status = HttpStatusCode.OK;
        handler.Revision = 8;
        await project.State.CheckRemoteAsync(api, "test");
        Assert.AreEqual(ProjectRemoteComparisonState.RemoteChanges, project.State.RemoteComparisonState);
        Assert.IsNull(project.State.ComparisonError);
    }

    [TestMethod]
    public void LowerServerRevision_IsUnknownWithoutDowngradingSavedBaseline()
    {
        var project = BoundProject();
        project.State.Observe(6, DateTime.MaxValue);
        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, project.State.RemoteComparisonState);
        Assert.AreEqual(7L, project.State.BaselineRevision);
        Assert.IsNotNull(project.State.ComparisonError);
    }

    [TestMethod]
    public void SnapshotRestore_PreservesLatestSaveCheckpointsAndDestinations()
    {
        var project = BoundProject();
        project.Save(FileName);
        var snapshot = FlowBloxProject.FromFile(FileName);
        project.ProjectDescription = "Saved after snapshot";
        project.State.AcknowledgePublication(project.CreateStateFingerprint(), 11, null);
        project.Save(FileName);
        snapshot.PreserveSaveStateFrom(project);
        Assert.AreEqual(11L, snapshot.State.BaselineRevision);
        Assert.AreEqual(FileName, snapshot.ProjectFilePath);
        Assert.AreEqual(ProjectSaveState.Unsaved, snapshot.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.LocalChanges, snapshot.State.ProjectSpaceSaveState);
    }

    [TestMethod]
    public void LocalSaveAs_ClearsBindingAndCheckpointWithoutChangingSourceFiles()
    {
        var project = BoundProject();
        project.Save(FileName);
        var source = File.ReadAllBytes(Path.ChangeExtension(FileName, ".fblocaldata"));
        project.Save(Path.Combine(_directory, "copy.fbprj"), true);
        Assert.IsNull(project.ProjectSpaceGuid);
        Assert.IsNull(project.State.BaselineRevision);
        Assert.AreEqual(ProjectSaveState.Saved, project.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.NotApplicable, project.State.ProjectSpaceSaveState);
        CollectionAssert.AreEqual(source, File.ReadAllBytes(Path.ChangeExtension(FileName, ".fblocaldata")));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void InputOverrides_AffectOnlyLocalDestinationAndSurviveReopen(bool hasRevision)
    {
        var project = BoundProject();
        var input = new FlowBlox.Core.Models.Components.FieldElement
        {
            Name = "Input_Value",
            UserField = true,
            UserFieldType = FlowBlox.Core.Enums.UserFieldTypes.Input,
            DefaultValue = "Default",
            StringValue = "Local first"
        };
        project.FlowBloxRegistry.Register(input);
        project.State.AcknowledgePublication(project.CreateStateFingerprint(), hasRevision ? 7 : null, null);
        project.Save(FileName);
        input.StringValue = "Local second";
        project.State.NotifyChange();
        Assert.AreEqual(ProjectSaveState.Unsaved, project.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.Saved, project.State.ProjectSpaceSaveState);
        project.Save(FileName);
        var reopened = FlowBloxProject.FromFile(FileName);
        Assert.AreEqual(ProjectSaveState.Saved, reopened.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.Saved, reopened.State.ProjectSpaceSaveState);
        Assert.AreEqual("Local second", reopened.UserFields.Single().StringValue);
    }

    [TestMethod]
    public async Task Publication_LocalSidecarFailurePreservesServerSuccessAndPendingLocalState()
    {
        var project = BoundProject();
        project.Save(FileName);
        var sidecar = Path.ChangeExtension(FileName, ".fblocaldata");
        File.Delete(sidecar);
        Directory.CreateDirectory(sidecar);
        using var api = new ProjectRevisionTestApi(new ProjectRevisionHttpHandler());
        var result = await project.SaveToProjectSpaceAsync(project.ProjectSpaceGuid, "test", api);
        Assert.IsTrue(result.Success);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.LocalSaveError));
        Assert.AreEqual(8L, project.State.BaselineRevision);
        Assert.AreEqual(ProjectSpaceContentState.Saved, project.State.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectSaveState.Unsaved, project.State.LocalSaveState);
    }

    [TestMethod]
    public void MissingRevision_PreservesContentCheckpointWithoutClaimingCurrent()
    {
        var project = BoundProject();
        project.Save(FileName);
        var sidecar = Path.ChangeExtension(FileName, ".fblocaldata");
        var data = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(sidecar));
        data.Remove("BaselineRevision");
        File.WriteAllText(sidecar, data.ToString());
        var reopened = FlowBloxProject.FromFile(FileName);
        reopened.State.Observe(9, null);
        Assert.AreEqual(ProjectSpaceContentState.Saved, reopened.State.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, reopened.State.RemoteComparisonState);
        Assert.IsFalse(reopened.State.IsDirty);
        reopened.ProjectDescription = "Unpublished changes without a numeric revision";
        reopened.State.NotifyChange();
        Assert.AreEqual(ProjectSpaceContentState.LocalChanges, reopened.State.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, reopened.State.RemoteComparisonState);
        Assert.IsTrue(reopened.State.IsDirty);
        Assert.IsNull(reopened.State.BaselineRevision);
    }

    [TestMethod]
    public void Rebinding_DiscardsOldBaselineAndObservationButRetainsLocalCheckpoint()
    {
        var project = BoundProject();
        project.Save(FileName);
        project.State.Observe(9, null);
        project.ProjectSpaceGuid = Guid.NewGuid().ToString();
        project.State.NotifyChange();
        Assert.IsNull(project.State.BaselineRevision);
        Assert.IsNull(project.State.ObservedRevision);
        Assert.IsNull(project.State.LastCheckedAt);
        Assert.AreEqual(ProjectSpaceContentState.Unknown, project.State.ProjectSpaceSaveState);
        Assert.AreEqual(ProjectSaveState.Unsaved, project.State.LocalSaveState);
        Assert.AreEqual(ProjectRemoteComparisonState.Unknown, project.State.RemoteComparisonState);
    }

    [TestMethod]
    public void GraphRoundTrip_KeepsSavedCheckpointsAfterRegistryInitialization()
    {
        var project = BoundProject();
        var registry = project.FlowBloxRegistry;
        using var registryScope = FlowBlox.Core.Provider.FlowBloxRegistryProvider.BeginScopedRegistry(registry);
        var start = registry.CreateFlowBlockUnregistered<FlowBlox.Core.Models.FlowBlocks.SequenceFlow.StartFlowBlock>();
        registry.PostProcessFlowBlockCreated(start);
        registry.Register(start);
        var selector = registry.CreateFlowBlockUnregistered<FlowBlox.Core.Models.FlowBlocks.Selection.RegexSelectorFlowBlock>();
        registry.PostProcessFlowBlockCreated(selector);
        registry.Register(selector);
        selector.RegularExpression = "Synthetic";
        start.ReferencedFlowBlocks.Add(selector);
        project.State.AcknowledgePublication(project.CreateStateFingerprint(), 7, null);
        project.Save(FileName);
        var reopened = FlowBloxProject.FromFile(FileName);
        FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.InitializeScopedProject(reopened);
        Assert.AreEqual(ProjectSaveState.Saved, reopened.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.Saved, reopened.State.ProjectSpaceSaveState);
    }

    [TestMethod]
    public void Reopen_PreservesSaveCheckpointsWhenRegistryDiscoversFieldsBeforeManagedObjects()
    {
        var project = BoundProject();
        var registry = project.FlowBloxRegistry;
        using var scope = FlowBlox.Core.Provider.FlowBloxRegistryProvider.BeginScopedRegistry(registry);
        registry.RegisterManagedObject(new FlowBlox.Core.Models.Components.Knowledge.Embeddings.OnnxTextEmbeddingProvider
        {
            Name = "Embedding"
        });
        var start = registry.CreateFlowBlockUnregistered<FlowBlox.Core.Models.FlowBlocks.SequenceFlow.StartFlowBlock>();
        registry.PostProcessFlowBlockCreated(start);
        registry.Register(start);
        var format = registry.CreateFlowBlockUnregistered<FlowBlox.Core.Models.FlowBlocks.TextOperations.FormatFlowBlock>();
        registry.PostProcessFlowBlockCreated(format);
        registry.Register(format);
        format.FormatExpression = "Synthetic content";
        format.ReferencedFlowBlocks.Add(start);
        project.State.AcknowledgePublication(project.CreateStateFingerprint(), 7, null);
        project.Save(FileName);

        var reopened = FlowBloxProject.FromFile(FileName);
        FlowBlox.Core.Provider.Project.FlowBloxProjectManager.Instance.InitializeScopedProject(reopened);

        Assert.AreEqual(ProjectSaveState.Saved, reopened.State.LocalSaveState);
        Assert.AreEqual(ProjectSpaceContentState.Saved, reopened.State.ProjectSpaceSaveState);
        Assert.AreEqual(7L, reopened.State.BaselineRevision);
    }

    [TestMethod]
    [DataRow(".fbprj")]
    [DataRow(".fbdeps")]
    public void ExternalFileChanges_RetainPublicationBaselineForSourceChoice(string extension)
    {
        var project = BoundProject();
        project.Save(FileName);
        var savedCheckpoint = ProjectStateService.ReadLocalComparison(FileName);
        var sidecar = Path.ChangeExtension(FileName, ".fblocaldata");
        var savedSidecar = File.ReadAllBytes(sidecar);
        File.AppendAllText(Path.ChangeExtension(FileName, extension), "\n ");

        var checkpoint = ProjectStateService.ReadLocalComparison(FileName, out var filesChanged);

        Assert.IsTrue(filesChanged);
        Assert.IsNotNull(checkpoint);
        Assert.AreEqual(7L, checkpoint.BaselineRevision);
        Assert.AreEqual(savedCheckpoint.ProjectSpaceFingerprint, checkpoint.ProjectSpaceFingerprint);
        Assert.IsNull(ProjectStateService.ReadLocalComparison(FileName));
        CollectionAssert.AreEqual(savedSidecar, File.ReadAllBytes(sidecar));
    }

    private static FlowBloxProject BoundProject()
    {
        var project = new FlowBloxProject
        {
            ProjectName = "Revision fixture",
            ProjectDescription = "Original",
            ProjectSpaceGuid = Guid.NewGuid().ToString(),
            ProjectSpaceEndpointUri = "https://revision.flowblox.test/"
        };
        project.RefreshOrderedTopLevelCollectionsForSerialization();
        project.State.AcknowledgePublication(project.CreateStateFingerprint(), 7, null);
        return project;
    }
}

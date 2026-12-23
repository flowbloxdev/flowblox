using System.ComponentModel;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;

namespace FlowBlox.Core.Models.Project;

/// <summary>
/// Tracks independent destination checkpoints. History resets never acknowledge a save.
/// A service belongs to one project session, so late checks cannot affect a different session.
/// </summary>
public sealed class ProjectStateService : IProjectStateService
{
    private readonly FlowBloxProject _project;
    private string _localCheckpoint;
    private string _currentPublished;
    private bool _initialized;
    private string _bindingKey;
    private int _checkGeneration;
    private CancellationTokenSource _checkCancellation;

    public ProjectStateService(FlowBloxProject project)
    {
        _project = project;
    }

    public event PropertyChangedEventHandler PropertyChanged;
    public event EventHandler LocalSaved;
    public event EventHandler ExternalWriteBatchCompleted;

    public string CapturePublishedFingerprint() => _project.CreateStateFingerprint();
    public void CompleteExternalWriteBatch()
    {
        NotifyChange(ProjectChangeReason.ExternalWrite);
        ExternalWriteBatchCompleted?.Invoke(this, EventArgs.Empty);
    }
    public ProjectSaveState LocalSaveState { get; private set; }
    public ProjectSpaceContentState ProjectSpaceSaveState { get; private set; }
    public ProjectRemoteComparisonState RemoteComparisonState { get; private set; }
    public long? BaselineRevision { get; private set; }
    public long? ObservedRevision { get; private set; }
    public DateTime? BaselineUpdatedAt { get; private set; }
    public DateTime? ObservedUpdatedAt { get; private set; }
    public DateTimeOffset? LastCheckedAt { get; private set; }
    public string ComparisonError { get; private set; }
    public string BaselineFingerprint { get; private set; }
    public long ExternalWriteCount { get; private set; }
    public bool IsStable => _project.ProjectSpaceVersion.HasValue;
    public bool IsNewProject => string.IsNullOrWhiteSpace(_project.ProjectFilePath) && !HasProjectSpace;
    public bool IsDirty => IsNewProject || LocalSaveState == ProjectSaveState.Unsaved
        || ProjectSpaceSaveState == ProjectSpaceContentState.LocalChanges;
    private bool HasProjectSpace => !string.IsNullOrWhiteSpace(_project.ProjectSpaceGuid);

    internal void Initialize(FlowBloxProjectLocalData localData = null)
    {
        if (_initialized)
        {
            NotifyChange(ProjectChangeReason.ContentReplaced);
            return;
        }

        _initialized = true;
        _bindingKey = BindingKey();
        BaselineRevision = Positive(localData?.BaselineRevision);
        BaselineUpdatedAt = localData?.BaselineUpdatedAt;
        BaselineFingerprint = localData?.FingerprintFormat == ProjectContentFingerprint.Format
            ? localData.ProjectSpaceFingerprint
            : null;
        if (!string.IsNullOrWhiteSpace(_project.ProjectFilePath))
        {
            try
            {
                _localCheckpoint = _project.CreateStateFingerprint(includeLocalData: true);
            }
            catch (Exception exception)
            {
                FlowBlox.Core.Logging.FlowBloxLogManager.Instance.GetLogger().Error("Failed to initialize the local project save checkpoint.", exception);
            }
        }
        NotifyChange();
    }

    public void NotifyChange(ProjectChangeReason reason = ProjectChangeReason.ContentChanged)
    {
        EnsureBinding();
        if (reason == ProjectChangeReason.ExternalWrite)
            ExternalWriteCount++;

        string currentLocal;
        try
        {
            _project.CreateStateFingerprints(out _currentPublished, out currentLocal);
        }
        catch (Exception exception)
        {
            Logging.FlowBloxLogManager.Instance.GetLogger().Error("Failed to compare project save checkpoints.", exception);
            LocalSaveState = string.IsNullOrWhiteSpace(_project.ProjectFilePath) ? ProjectSaveState.NotApplicable : ProjectSaveState.Unsaved;
            ProjectSpaceSaveState = HasProjectSpace ? ProjectSpaceContentState.LocalChanges : ProjectSpaceContentState.NotApplicable;
            ComparisonError = exception.Message;
            RemoteComparisonState = HasProjectSpace && !IsStable ? ProjectRemoteComparisonState.Unknown : ProjectRemoteComparisonState.NotApplicable;
            Changed();
            return;
        }
        LocalSaveState = string.IsNullOrWhiteSpace(_project.ProjectFilePath) && _project.ProjectSpaceDependencyOverrides.Count == 0
            ? ProjectSaveState.NotApplicable
            : currentLocal == _localCheckpoint
                ? ProjectSaveState.Saved
                : ProjectSaveState.Unsaved;
        ProjectSpaceSaveState = !HasProjectSpace ? ProjectSpaceContentState.NotApplicable
            : BaselineFingerprint == null ? ProjectSpaceContentState.Unknown
            : _currentPublished == BaselineFingerprint ? ProjectSpaceContentState.Saved : ProjectSpaceContentState.LocalChanges;
        RecomputeComparison();
        Changed();
    }

    internal void MarkLocalPersistenceFailed()
    {
        _localCheckpoint = null;
        NotifyChange();
    }

    internal void AcknowledgeLocalSave(string checkpoint)
    {
        _initialized = true;
        _localCheckpoint = checkpoint;
        NotifyChange();
        LocalSaved?.Invoke(this, EventArgs.Empty);
    }

    public void AcknowledgePublication(string submittedFingerprint, long? revision, DateTime? updatedAt)
    {
        _initialized = true;
        EnsureBinding();
        CancelCheck();
        BaselineFingerprint = submittedFingerprint;
        BaselineRevision = Positive(revision);
        BaselineUpdatedAt = updatedAt;
        ObservedRevision = BaselineRevision;
        ObservedUpdatedAt = updatedAt;
        ComparisonError = null;
        NotifyChange();
    }

    public void Observe(long? revision, DateTime? updatedAt)
    {
        EnsureBinding();
        if (!Positive(revision).HasValue)
        {
            ComparisonError = "Missing server revision.";
            RemoteComparisonState = ProjectRemoteComparisonState.Unknown;
            Changed();
            return;
        }
        ObservedRevision = Positive(revision);
        ObservedUpdatedAt = updatedAt;
        LastCheckedAt = DateTimeOffset.UtcNow;
        ComparisonError = !ObservedRevision.HasValue ? "Missing server revision."
            : BaselineRevision.HasValue && ObservedRevision < BaselineRevision ? "Server revision is below the saved baseline."
            : null;
        RecomputeComparison();
        Changed();
    }

    public async Task CheckRemoteAsync(FlowBloxWebApiService api, string token, CancellationToken cancellationToken = default)
    {
        EnsureBinding();
        if (!HasProjectSpace || IsStable)
        {
            NotifyChange();
            return;
        }

        CancelCheck();
        var generation = _checkGeneration;
        var guid = _project.ProjectSpaceGuid;
        var endpoint = _project.ProjectSpaceEndpointUri;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cancellation.CancelAfter(TimeSpan.FromSeconds(15));
        _checkCancellation = cancellation;
        RemoteComparisonState = ProjectRemoteComparisonState.Checking;
        Changed();
        try
        {
            var response = await api.GetProjectAsync(new FbProjectRequest { Guid = guid }, token, cancellation.Token);
            if (generation != _checkGeneration || 
                guid != _project.ProjectSpaceGuid || 
                endpoint != _project.ProjectSpaceEndpointUri)
            {
                return;
            }
                
            if (response?.Success != true || response.ResultObject == null)
                throw new InvalidOperationException(response?.ErrorMessage ?? "No Project Space metadata returned.");

            _checkCancellation = null;
            Observe(response.ResultObject.Revision, response.ResultObject.UpdatedAt);
            if (!BaselineRevision.HasValue)
                return;
            if (ComparisonError != null)
                throw new InvalidDataException(ComparisonError);
        }
        catch (OperationCanceledException) when (generation != _checkGeneration || cancellationToken.IsCancellationRequested)
        {
            // Closing/replacing the session is expected.
        }
        catch (Exception exception)
        {
            if (generation != _checkGeneration)
                return;
            _checkCancellation = null;
            ComparisonError = exception.Message;
            RemoteComparisonState = ProjectRemoteComparisonState.Unknown;
            Changed();
            throw;
        }
        finally
        {
            if (ReferenceEquals(_checkCancellation, cancellation))
                _checkCancellation = null;
        }
    }

    public void CancelCheck()
    {
        _checkGeneration++;
        _checkCancellation?.Cancel();
        _checkCancellation = null;
    }

    internal void ClearRemoteObservation()
    {
        CancelCheck();
        ObservedRevision = null;
        ObservedUpdatedAt = null;
        LastCheckedAt = null;
        ComparisonError = null;
        RecomputeComparison();
        Changed();
    }

    internal void ClearProjectSpaceCheckpoint()
    {
        CancelCheck();
        _bindingKey = BindingKey();
        BaselineRevision = null;
        BaselineFingerprint = null;
        BaselineUpdatedAt = null;
        ObservedRevision = null;
        ObservedUpdatedAt = null;
        LastCheckedAt = null;
        ComparisonError = null;
    }

    internal void CopyCheckpointsFrom(ProjectStateService source)
    {
        _initialized = true;
        _bindingKey = BindingKey();
        _localCheckpoint = source._localCheckpoint;
        BaselineFingerprint = source.BaselineFingerprint;
        BaselineRevision = source.BaselineRevision;
        BaselineUpdatedAt = source.BaselineUpdatedAt;
        ObservedRevision = source.ObservedRevision;
        ObservedUpdatedAt = source.ObservedUpdatedAt;
        LastCheckedAt = source.LastCheckedAt;
        ComparisonError = source.ComparisonError;
        NotifyChange(ProjectChangeReason.ContentReplaced);
    }

    private void RecomputeComparison()
    {
        if (!HasProjectSpace || IsStable)
            RemoteComparisonState = ProjectRemoteComparisonState.NotApplicable;
        else if (_checkCancellation != null)
            RemoteComparisonState = ProjectRemoteComparisonState.Checking;
        else if (ComparisonError != null || !BaselineRevision.HasValue || !ObservedRevision.HasValue
            || ProjectSpaceSaveState == ProjectSpaceContentState.Unknown)
            RemoteComparisonState = ProjectRemoteComparisonState.Unknown;
        else
            RemoteComparisonState = CompareRevisions(BaselineRevision, ObservedRevision, ProjectSpaceSaveState == ProjectSpaceContentState.LocalChanges);
    }

    private string BindingKey()
    {
        var guid = Guid.TryParse(_project.ProjectSpaceGuid, out var identity)
            ? identity.ToString("N") : _project.ProjectSpaceGuid ?? string.Empty;
        return guid + "|" + _project.ProjectSpaceEndpointUri?.TrimEnd('/') + "|" + _project.ProjectSpaceVersion;
    }

    private void EnsureBinding()
    {
        if (!string.Equals(_bindingKey, BindingKey(), StringComparison.OrdinalIgnoreCase))
            ClearProjectSpaceCheckpoint();
    }

    public static ProjectRemoteComparisonState CompareRevisions(long? baseline, long? observed, bool ownChanges)
    {
        if (baseline <= 0 || !baseline.HasValue || observed <= 0 || !observed.HasValue || observed < baseline)
            return ProjectRemoteComparisonState.Unknown;
        if (observed == baseline)
            return ProjectRemoteComparisonState.Current;
        return ownChanges ? ProjectRemoteComparisonState.Conflict : ProjectRemoteComparisonState.RemoteChanges;
    }

    /// <summary>
    /// Reads a verified on-disk checkpoint without loading project components or extensions.
    /// Missing, legacy or externally changed checkpoints return null as an expected Unknown state.
    /// </summary>
    public static FlowBloxProjectLocalData ReadLocalComparison(string projectFile)
    {
        var checkpoint = ReadLocalComparison(projectFile, out var localFilesChanged);
        return localFilesChanged ? null : checkpoint;
    }

    /// <summary>
    /// Reads the saved checkpoint and reports external file changes without advancing its publication baseline.
    /// </summary>
    public static FlowBloxProjectLocalData ReadLocalComparison(string projectFile, out bool localFilesChanged)
    {
        localFilesChanged = false;
        var sidecar = Path.ChangeExtension(projectFile, ".fblocaldata");
        var dependencies = Path.ChangeExtension(projectFile, ".fbdeps");
        if (!File.Exists(sidecar) || 
            !File.Exists(projectFile) || 
            !File.Exists(dependencies))
        {
            return null;
        }

        try
        {
            var data = Newtonsoft.Json.JsonConvert.DeserializeObject<FlowBloxProjectLocalData>(File.ReadAllText(sidecar));
            if (data == null || data.FingerprintFormat != ProjectContentFingerprint.Format || 
                string.IsNullOrWhiteSpace(data.ProjectSpaceFingerprint) || 
                string.IsNullOrWhiteSpace(data.LocalPublishedFingerprint) ||
                string.IsNullOrWhiteSpace(data.ProjectFileHash) ||
                string.IsNullOrWhiteSpace(data.DependenciesFileHash))
            {
                return null;
            }
                
            localFilesChanged = FileHash(projectFile) != data.ProjectFileHash
                || FileHash(dependencies) != data.DependenciesFileHash;
            return data;
        }
        catch (IOException)
        {
            return null;
        }
        catch (Newtonsoft.Json.JsonException)
        {
            return null;
        }
    }

    private static string FileHash(string file) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(file)));

    private static long? Positive(long? revision) => revision > 0 ? revision : null;
    private void Changed() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(null));
}

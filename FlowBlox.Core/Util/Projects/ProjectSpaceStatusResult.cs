using FlowBlox.Core.Models.Project;

namespace FlowBlox.Core.Util.Projects;

/// <summary>
/// Read-only status of saved files and their Project Space working revision.
/// </summary>
public sealed class ProjectSpaceStatusResult
{
    public string File { get; set; }
    public string ProjectSpaceGuid { get; set; }
    public string ProjectSpaceEndpointUri { get; set; }
    public int? ProjectSpaceVersion { get; set; }
    public ProjectSaveState LocalSaveState { get; set; }
    public ProjectSpaceContentState ProjectSpaceSaveState { get; set; }
    public ProjectRemoteComparisonState RemoteComparisonState { get; set; }
    public long? BaselineRevision { get; set; }
    public long? ObservedRevision { get; set; }
    public DateTime? BaselineUpdatedAt { get; set; }
    public DateTime? ObservedUpdatedAt { get; set; }
    public DateTimeOffset? LastCheckedAt { get; set; }
    public bool? RemoteCheckSucceeded { get; set; }
    public string ErrorCode { get; set; }
    public string Error { get; set; }
}

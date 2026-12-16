using System.ComponentModel;

namespace FlowBlox.Core.Models.Project;

public interface IProjectStateService : INotifyPropertyChanged
{
    ProjectSaveState LocalSaveState { get; }
    ProjectSpaceContentState ProjectSpaceSaveState { get; }
    ProjectRemoteComparisonState RemoteComparisonState { get; }
    bool IsNewProject { get; }
    bool IsDirty { get; }
    long? BaselineRevision { get; }
    long? ObservedRevision { get; }
    void NotifyChange(ProjectChangeReason reason = ProjectChangeReason.ContentChanged);
}

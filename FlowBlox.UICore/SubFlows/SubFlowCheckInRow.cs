using System.ComponentModel;
using System.Windows.Media;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.IconPacks;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowCheckInRow : INotifyPropertyChanged
{
    private object _selection = SubFlowCheckInAction.Skip;

    internal SubFlowCheckInRow(SubFlowProject node, bool isRoot)
    {
        Key = SubFlowPublicationOrder.Key(node);
        Name = node.Name;
        File = SubFlowPublicationOrder.LocalFile(node);
        IsRoot = isRoot;
        Description = node.Description;
        IsStable = node.ResolvedVersion.HasValue;
        IsRemoteOnly = node.Reference.IsRemote && string.IsNullOrWhiteSpace(File);
        Detail = Text("CheckInLoading");
    }

    internal string Key { get; }
    internal string File { get; }
    internal FlowBloxProject? Project { get; private set; }
    internal bool IsRoot { get; }
    internal bool IsNew => Project != null && string.IsNullOrWhiteSpace(Project.ProjectSpaceGuid);
    internal bool IsStable { get; private set; }
    internal bool CanSaveLocally => Project != null && !IsStable;
    internal bool Completed { get; private set; }
    internal DateTime[] FileTimes { get; set; } = [];
    internal SubFlowCheckInAction Action => Selected is SubFlowCheckInAction action ? action : SubFlowCheckInAction.Skip;
    internal bool LinksCallers => Action is SubFlowCheckInAction.SaveAndLink or SubFlowCheckInAction.LinkExisting;
    internal bool Publishes => Action is SubFlowCheckInAction.Save or SubFlowCheckInAction.SaveAndLink;

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Name { get; }
    public string Description { get; set; }
    public bool IsRemoteOnly { get; }
    public bool IsAlreadySaved { get; private set; }
    private bool CanLinkExisting { get; set; }
    public bool IsNotApplicable => IsRemoteOnly || (IsAlreadySaved && !CanLinkExisting);
    public bool CanEdit => !IsInitializing && CanSaveLocally && !IsNotApplicable && !Completed;
    public bool CanEditDescription => IsNew && CanEdit && Choices.Any(choice => Equals(choice.Value, SubFlowCheckInAction.Save));
    public string Scope => IsRoot ? Text("CheckInCurrent") : IsStable ? Text("CheckInStableScope")
        : Project == null ? Text("CheckInRemote") : IsNew ? Text("CheckInLocal") : Text("CheckInWorking");
    public IReadOnlyList<SelectionDropDown.Item> Choices { get; private set; } = [];
    public object Selected
    {
        get => _selection;
        set
        {
            if (Equals(_selection, value))
                return;
            _selection = value;
            Changed(nameof(Selected));
        }
    }

    public bool IsInitializing { get; private set; } = true;
    public string SyncStatus { get; private set; } = string.Empty;
    public bool ShowsLocalChanges => Project is { } project &&
        !IsStable &&
        !IsNew &&
        project.State.ComparisonError == null &&
        project.State.ProjectSpaceSaveState == ProjectSpaceContentState.LocalChanges &&
        project.State.RemoteComparisonState is not (ProjectRemoteComparisonState.RemoteChanges or ProjectRemoteComparisonState.Conflict);

    public string Detail { get; private set; }
    public PackIconMaterialKind ProgressIcon { get; private set; } = PackIconMaterialKind.ClockOutline;
    public Brush ProgressBrush { get; private set; } = Brushes.SlateGray;

    internal void Initialize(
        FlowBloxProject? project,
        DateTime[] fileTimes,
        bool canPublish,
        bool hasLocalCaller,
        string status,
        string? error = null)
    {
        Project = project;
        FileTimes = fileTimes;
        IsStable |= project?.ProjectSpaceVersion.HasValue == true;
        IsAlreadySaved = project != null && !IsStable
            && project.State.LocalSaveState == ProjectSaveState.Saved
            && project.State.ProjectSpaceSaveState == ProjectSpaceContentState.Saved
            && project.State.RemoteComparisonState == ProjectRemoteComparisonState.Current;
        CanLinkExisting = canPublish && !IsNew && hasLocalCaller;
        SyncStatus = IsAlreadySaved ? Text("CheckInNoLocalChanges") : status;
        var choices = new List<SelectionDropDown.Item>();
        if (!IsNotApplicable)
            choices.Add(Choice(SubFlowCheckInAction.Skip));
        if (CanSaveLocally && !IsAlreadySaved)
            choices.Add(Choice(SubFlowCheckInAction.SaveLocal));
        if (canPublish && !IsAlreadySaved)
            choices.Add(Choice(SubFlowCheckInAction.Save));
        if (canPublish && IsNew && hasLocalCaller)
            choices.Add(Choice(SubFlowCheckInAction.SaveAndLink));
        if (CanLinkExisting)
            choices.Add(Choice(SubFlowCheckInAction.LinkExisting));
        Choices = choices;
        Detail = error ?? (IsRemoteOnly ? Text("CheckInNoWorkingCopy")
            : CanLinkExisting ? Text("CheckInLinkPending")
            : IsAlreadySaved ? Text("CheckInNoLocalChanges") : canPublish ? Text("CheckInPending") : IsStable ? Text("CheckInStable")
            : project == null ? Text("CheckInNoWorkingCopy") : Text("CheckInNoAccess"));
        IsInitializing = false;
        Changed(nameof(Choices));
        Changed(nameof(IsInitializing));
        Changed(nameof(IsNotApplicable));
        Changed(nameof(CanEdit));
        Changed(nameof(CanEditDescription));
        Changed(nameof(SyncStatus));
        Changed(nameof(ShowsLocalChanges));
        Changed(nameof(Detail));
        Changed(nameof(Scope));
        if (canPublish && CanEdit && !IsAlreadySaved)
            Selected = IsNew && hasLocalCaller ? SubFlowCheckInAction.SaveAndLink : SubFlowCheckInAction.Save;
    }

    internal void Working()
    {
        var linkOnly = Action == SubFlowCheckInAction.LinkExisting;
        SetProgress(linkOnly ? PackIconMaterialKind.LinkVariant : PackIconMaterialKind.CloudUploadOutline,
            Brushes.SteelBlue, Text(linkOnly ? "CheckInLinking" : "CheckInWorkingNow"));
    }
    internal void Failed(string detail) => SetProgress(PackIconMaterialKind.AlertCircleOutline, Brushes.Firebrick, detail);

    internal void Saved(bool published, string? localError) => Complete(
        Text(published ? "CheckInSaved" : "CheckInSavedLocally"), localError);

    internal void Linked() => Complete(Text("CheckInLinked"), localError: null);

    private void Complete(string detail, string? localError)
    {
        Completed = true;
        if (localError == null)
            SetProgress(PackIconMaterialKind.CheckCircleOutline, Brushes.SeaGreen, detail);
        else
            Failed(ProjectStatePresentation.Text("LocalSaveFailed") + " " + localError);
        if (Project is { } project)
        {
            SyncStatus = SubFlowSyncStatus.Present(project);
            Changed(nameof(SyncStatus));
            Changed(nameof(ShowsLocalChanges));
        }
        Changed(nameof(CanEdit));
        Changed(nameof(CanEditDescription));
        Changed(nameof(Scope));
    }

    private void SetProgress(PackIconMaterialKind icon, Brush color, string detail)
    {
        ProgressIcon = icon;
        ProgressBrush = color;
        Detail = detail;
        Changed(nameof(ProgressIcon));
        Changed(nameof(ProgressBrush));
        Changed(nameof(Detail));
    }

    internal static SelectionDropDown.Item Choice(SubFlowCheckInAction action) => new(Text("CheckInAction" + action), action, null);
    private static string Text(string key) => SubFlowNodeViewModel.Text(key);
    private void Changed(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}

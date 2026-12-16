using FlowBlox.Core;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Utilities;

public static class ProjectStatePresentation
{
    public const string NeutralColor = "#BCCDD4";
    public const string SavedColor = "#9CBCC8";
    public const string WarningColor = "#E3B66F";
    public const string ConflictColor = "#DE8792";

    public static string Text(string suffix) => FlowBloxResourceUtil.GetLocalizedString("ProjectState_" + suffix, typeof(FlowBloxTexts));
    public static string SaveText(ProjectSaveState state) => Text("Save_" + state);
    public static string RemoteText(ProjectRemoteComparisonState state)
        => state == ProjectRemoteComparisonState.RemoteChanges ? Text("RemoteChanges") : Text("Remote_" + state);
    public static string SaveColor(ProjectSaveState state) => state switch
    {
        ProjectSaveState.Saved => SavedColor,
        ProjectSaveState.Unsaved => WarningColor,
        _ => NeutralColor
    };
    public static string RemoteColor(ProjectRemoteComparisonState state) => state switch
    {
        ProjectRemoteComparisonState.Conflict => ConflictColor,
        ProjectRemoteComparisonState.RemoteChanges => WarningColor,
        _ => NeutralColor
    };

    public static string ProjectSpaceText(
        ProjectSpaceContentState saveState,
        ProjectRemoteComparisonState comparison,
        bool isStable = false)
    {
        if (comparison == ProjectRemoteComparisonState.Conflict)
            return RemoteText(comparison);
        if (comparison == ProjectRemoteComparisonState.RemoteChanges)
            return Text("RemoteChanges");
        if (saveState == ProjectSpaceContentState.LocalChanges)
            return Text("LocalChanges");
        if (isStable)
            return Text("Stable");
        if (saveState == ProjectSpaceContentState.Saved)
            return SaveText(ProjectSaveState.Saved);
        if (comparison == ProjectRemoteComparisonState.Checking)
            return RemoteText(comparison);
        return string.Empty;
    }

    public static string ProjectSpaceColor(ProjectSpaceContentState saveState, ProjectRemoteComparisonState comparison)
        => comparison is ProjectRemoteComparisonState.RemoteChanges or ProjectRemoteComparisonState.Conflict
            ? RemoteColor(comparison)
            : saveState switch
            {
                ProjectSpaceContentState.Saved => SavedColor,
                ProjectSpaceContentState.LocalChanges => WarningColor,
                _ => NeutralColor
            };

    public static string ProjectSpaceHint(ProjectSpaceContentState saveState, ProjectRemoteComparisonState comparison)
        => comparison switch
        {
            ProjectRemoteComparisonState.Conflict => Text("ConflictHint"),
            ProjectRemoteComparisonState.RemoteChanges => Text("RemoteChangesHint"),
            _ when saveState == ProjectSpaceContentState.LocalChanges => Text("LocalChangesHint"),
            _ => string.Empty
        };

    public static string Details(FlowBloxProject project) => string.Format(
        Text("Details"),
        project.ProjectFilePath,
        project.ProjectSpaceGuid,
        project.State.BaselineRevision?.ToString() ?? Text("Save_Unknown"),
        project.State.ObservedRevision?.ToString() ?? Text("Save_Unknown"),
        project.State.BaselineUpdatedAt?.ToString("g") ?? string.Empty,
        project.State.LastCheckedAt?.ToLocalTime().ToString("g") ?? string.Empty,
        project.State.ComparisonError == null ? RemoteText(project.State.RemoteComparisonState) : Text("CheckFailed"));
}

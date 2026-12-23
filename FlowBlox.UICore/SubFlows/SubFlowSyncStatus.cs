using FlowBlox.Core.Authentication;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.SubFlows;

internal static class SubFlowSyncStatus
{
    internal static async Task<string> ReadAsync(string file, CancellationToken cancellationToken)
    {
        var project = await Task.Run(() => FlowBloxProject.FromFile(file), cancellationToken).ConfigureAwait(false);
        return await ReadAsync(project, cancellationToken).ConfigureAwait(false);
    }

    internal static async Task<string> ReadAsync(FlowBloxProject project, CancellationToken cancellationToken)
    {
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        if (!string.IsNullOrWhiteSpace(project.ProjectSpaceGuid) && !project.ProjectSpaceVersion.HasValue)
        {
            try
            {
                var api = new FlowBloxWebApiService(project.ProjectSpaceEndpointUri);
                var token = FlowBloxAccountManager.Instance.GetUserToken(api.BaseUrl);
                await project.State.CheckRemoteAsync(api, token, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn("Failed to check the Project Space working copy status.", exception);
                return ProjectStatePresentation.Text("CheckFailed");
            }
        }
        return Present(project);
    }

    internal static string Present(FlowBloxProject project)
    {
        if (string.IsNullOrWhiteSpace(project.ProjectSpaceGuid))
            return SubFlowNodeViewModel.Text("SyncNotApplicable");
        if (project.ProjectSpaceVersion.HasValue)
            return ProjectStatePresentation.Text("Stable");
        if (project.State.ComparisonError != null)
            return ProjectStatePresentation.Text("CheckFailed");
        var label = ProjectStatePresentation.ProjectSpaceText(project.State.ProjectSpaceSaveState, project.State.RemoteComparisonState);
        return string.IsNullOrWhiteSpace(label) ? ProjectStatePresentation.Text("Remote_Unknown") : label;
    }

    internal static string FailureText(FlowBloxWebApiService.ApiResponse? response) => response?.ErrorCode switch
    {
        "PROJECT_REVISION_CONFLICT" => ProjectStatePresentation.Text("ConflictMessage"),
        "PROJECT_REVISION_UNKNOWN" => ProjectStatePresentation.Text("UnknownRevision"),
        _ => response?.ErrorMessage ?? SubFlowNodeViewModel.Text("CheckInFailed")
    };
}

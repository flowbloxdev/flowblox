using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using static FlowBlox.Core.ExternalServices.FlowBloxWebApi.FlowBloxWebApiService;

namespace FlowBlox.Core.Util.Projects;

public sealed class ProjectSpaceSaveService(FlowBloxWebApiService api, string token)
{
    private delegate Task<ProjectSpaceUploadResult> UploadProjectContentAsync(string contentBase64);

    public Task<ApiResponse> CreateAsync(
        FlowBloxProject project,
        FbProjectCreateRequest request,
        bool generateNewProjectGuid = false,
        bool detachLocalFile = true)
    {
        return PublishAsync(project, generateNewProjectGuid, detachLocalFile, async content =>
        {
            request.ContentBase64 = content;
            var response = await api.CreateProjectAsync(token, request);
            if (response?.Success == true && !Guid.TryParse(response.ProjectGuid, out _))
            {
                return new ProjectSpaceUploadResult(
                    Failure("Project Space did not return a valid GUID after publication."),
                    projectSpaceGuid: null);
            }

            return new ProjectSpaceUploadResult(response, response?.ProjectGuid);
        });
    }

    public Task<ApiResponse> UpdateAsync(
        FlowBloxProject project,
        string projectGuid,
        FbProjectChangeRequest? request = null,
        bool generateNewProjectGuid = false)
    {
        var updatesCurrentBinding = SameProjectGuid(project.ProjectSpaceGuid, projectGuid);
        if (project.ProjectSpaceVersion.HasValue && (updatesCurrentBinding || !generateNewProjectGuid))
            return Task.FromResult(Failure("A stable Project Space version cannot be updated."));

        if (string.IsNullOrWhiteSpace(projectGuid))
            return Task.FromResult(Failure("ProjectGuid is missing."));

        request ??= new FbProjectChangeRequest();
        request.ProjectGuid = projectGuid;
        if (updatesCurrentBinding)
            request.ExpectedRevision ??= project.State.BaselineRevision;

        if (request.ExpectedRevision is not > 0)
            return Task.FromResult(UnknownRevision());

        var currentEndpoint = project.ProjectSpaceEndpointUri;
        if (updatesCurrentBinding && !string.IsNullOrWhiteSpace(currentEndpoint)
            && !string.Equals(currentEndpoint.TrimEnd('/'), api.BaseUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
        {
            return Task.FromResult(Failure("The working copy belongs to a different Project Space endpoint."));
        }

        return PublishAsync(project, generateNewProjectGuid, detachLocalFile: true, async content =>
        {
            request.ContentBase64 = content;
            var response = await UpdateWorkingAsync(request);
            return new ProjectSpaceUploadResult(response, projectGuid);
        });
    }

    public Task<ApiResponse> UpdateMetadataAsync(FbProjectChangeRequest request)
    {
        if (!string.IsNullOrEmpty(request.ContentBase64))
            throw new ArgumentException("Metadata updates cannot include project content.", nameof(request));

        return UpdateWorkingAsync(request);
    }

    private Task<ApiResponse> UpdateWorkingAsync(FbProjectChangeRequest request) => request.ExpectedRevision is > 0
        ? api.UpdateProjectAsync(token, request)
        : Task.FromResult(UnknownRevision());

    private static bool SameProjectGuid(string? current, string? target)
    {
        if (string.Equals(current, target, StringComparison.OrdinalIgnoreCase))
            return true;

        return Guid.TryParse(current, out var currentGuid)
            && Guid.TryParse(target, out var targetGuid)
            && currentGuid == targetGuid;
    }

    private static ApiResponse Failure(string message) => new() { Success = false, ErrorMessage = message };

    private static ApiResponse UnknownRevision() => new()
    {
        Success = false,
        ErrorCode = "PROJECT_REVISION_UNKNOWN",
        ErrorMessage = "The working revision is unknown. Reload the working copy before saving."
    };

    private async Task<ApiResponse> PublishAsync(
        FlowBloxProject project,
        bool generateNewProjectGuid,
        bool detachLocalFile,
        UploadProjectContentAsync upload)
    {
        var previousProjectGuid = project.ProjectGuid;
        ApiResponse? committedPublication = null;
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        try
        {
            if (generateNewProjectGuid)
                project.ProjectGuid = Guid.NewGuid();

            var content = project.CreateProjectSpaceZipBase64();
            // Record the fingerprint of the content submitted with this request.
            var submittedFingerprint = project.CreateStateFingerprint();
            var uploadResult = await upload(content);
            var response = uploadResult.Response;
            if (response == null)
                return Failure("Project Space returned no publication result.");

            if (!response.Success)
            {
                if (response.ErrorCode == "PROJECT_REVISION_CONFLICT")
                    project.State.Observe(response.Revision, response.UpdatedAt);

                return response;
            }

            // Beyond this point a failure is local. The remote publication already succeeded.
            committedPublication = response;
            project.ProjectSpaceGuid = uploadResult.ProjectSpaceGuid;
            project.ProjectSpaceEndpointUri = api.BaseUrl;
            project.ProjectSpaceVersion = null;

            if (generateNewProjectGuid)
            {
                if (detachLocalFile)
                    project.SetProjectFilePath(null);

                project.OnProjectGuidChanged(previousProjectGuid, project.ProjectGuid);
            }

            project.State.AcknowledgePublication(submittedFingerprint, response.Revision, response.UpdatedAt);
            SaveLocalWorkingCopy(project, response);
            return response;
        }
        catch (Exception exception)
        {
            if (committedPublication != null)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Project Space publication succeeded, but local state could not be updated.", exception);
                committedPublication.LocalSaveError = exception.Message;
                project.State.MarkLocalPersistenceFailed();
                return committedPublication;
            }

            FlowBloxLogManager.Instance.GetLogger().Error("Failed to publish the Project Space working copy.", exception);
            return Failure(exception.Message);
        }
        finally
        {
            if (generateNewProjectGuid && committedPublication == null)
                project.ProjectGuid = previousProjectGuid;
        }
    }

    private static void SaveLocalWorkingCopy(FlowBloxProject project, ApiResponse publication)
    {
        if (!File.Exists(project.ProjectFilePath))
            return;

        try
        {
            project.Save(project.ProjectFilePath);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Project Space publication succeeded, but local project persistence failed.", exception);
            publication.LocalSaveError = exception.Message;
            project.State.MarkLocalPersistenceFailed();
        }
    }
}

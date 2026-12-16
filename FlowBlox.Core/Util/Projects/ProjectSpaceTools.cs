using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;

namespace FlowBlox.Core.Util.Projects;

/// <summary>
/// Transfers editable Project Space projects without starting a runtime or materializing input files.
/// </summary>
public sealed class ProjectSpaceTools
{
    private readonly FlowBloxWebApiService _api;
    private readonly string _token;

    public ProjectSpaceTools(FlowBloxWebApiService api, string token = "")
    {
        _api = api;
        _token = token;
    }

    public async Task<List<FbProjectResult>> ListAsync(bool privateProjects, string query, bool mine = false, FbProjectClassification? classification = null)
    {
        var response = await _api.GetProjectsAsync(_token, privateProjects || mine, query, classification);
        RequireSuccess(response);
        return (response.ResultObject ?? new())
            .Where(project => mine || project.Visibility == (privateProjects ? FbProjectVisibility.Private : FbProjectVisibility.Public))
            .ToList();
    }

    /// <summary>
    /// Compares the saved local checkpoint with one metadata request. Never loads or writes project contents.
    /// </summary>
    public async Task<ProjectSpaceStatusResult> StatusAsync(string file, CancellationToken cancellationToken = default)
    {
        file = Path.GetFullPath(file);
        var shortcut = Models.Project.Launcher.ProjectShortcut.FromFile(file);
        var checkpoint = ProjectStateService.ReadLocalComparison(file);
        var result = new ProjectSpaceStatusResult
        {
            File = file,
            ProjectSpaceGuid = shortcut.ProjectSpaceGuid,
            ProjectSpaceEndpointUri = shortcut.ApiEndpoint,
            ProjectSpaceVersion = shortcut.ProjectSpaceVersion,
            LocalSaveState = checkpoint == null ? ProjectSaveState.Unknown : ProjectSaveState.Saved,
            ProjectSpaceSaveState = ProjectSpaceContentState.NotApplicable,
            RemoteComparisonState = ProjectRemoteComparisonState.NotApplicable,
            BaselineRevision = checkpoint?.BaselineRevision > 0 ? checkpoint.BaselineRevision : null,
            BaselineUpdatedAt = checkpoint?.BaselineUpdatedAt
        };
        if (string.IsNullOrWhiteSpace(shortcut.ProjectSpaceGuid))
            return result;
        if (!string.Equals(shortcut.ApiEndpoint?.TrimEnd('/'), _api.BaseUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The project is bound to a different Project Space endpoint.");
        if (!Guid.TryParse(shortcut.ProjectSpaceGuid, out _))
            throw new ArgumentException("A valid Project Space GUID is required.");

        result.ProjectSpaceSaveState = checkpoint == null
            ? ProjectSpaceContentState.Unknown
            : checkpoint.LocalPublishedFingerprint == checkpoint.ProjectSpaceFingerprint
                ? ProjectSpaceContentState.Saved
                : ProjectSpaceContentState.LocalChanges;
        if (shortcut.ProjectSpaceVersion.HasValue)
            return result;

        result.RemoteComparisonState = ProjectRemoteComparisonState.Unknown;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var response = await _api.GetProjectAsync(new FbProjectRequest { Guid = shortcut.ProjectSpaceGuid }, _token, timeout.Token);
            result.LastCheckedAt = DateTimeOffset.UtcNow;
            result.RemoteCheckSucceeded = response?.Success == true && response.ResultObject != null;
            if (result.RemoteCheckSucceeded != true)
            {
                result.ErrorCode = response?.ErrorCode;
                result.Error = response?.ErrorMessage ?? "No Project Space metadata returned.";
                return result;
            }
            result.ObservedRevision = response.ResultObject.Revision > 0 ? response.ResultObject.Revision : null;
            result.ObservedUpdatedAt = response.ResultObject.UpdatedAt;
            if (result.ProjectSpaceSaveState != ProjectSpaceContentState.Unknown)
            {
                result.RemoteComparisonState = ProjectStateService.CompareRevisions(
                    result.BaselineRevision, result.ObservedRevision, result.ProjectSpaceSaveState == ProjectSpaceContentState.LocalChanges);
            }
            return result;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            result.LastCheckedAt = DateTimeOffset.UtcNow;
            result.RemoteCheckSucceeded = false;
            result.Error = exception.Message;
            return result;
        }
    }

    public async Task<ProjectSpaceTransferResult> DownloadAsync(string guid, string directory, bool overwrite)
    {
        var metadata = await GetMetadataAsync(guid);
        var fileName = IOUtil.GetValidFileName(metadata.Name).Trim();
        if (string.IsNullOrWhiteSpace(fileName))
            fileName = guid;
        var file = Path.GetFullPath(Path.Combine(directory, fileName + ".fbprj"));
        return await DownloadToFileAsync(metadata, file, overwrite);
    }

    public async Task<ProjectSpaceTransferResult> ReloadAsync(string file, bool overwrite)
    {
        file = Path.GetFullPath(file);
        var project = FlowBloxProject.FromFile(file);
        if (string.IsNullOrWhiteSpace(project.ProjectSpaceGuid))
            throw new InvalidOperationException("Reload requires a local project bound to Project Space.");
        if (!string.Equals(project.ProjectSpaceEndpointUri?.TrimEnd('/'), _api.BaseUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The project is bound to a different Project Space endpoint.");
        var metadata = await GetMetadataAsync(project.ProjectSpaceGuid);
        return await DownloadToFileAsync(metadata, file, overwrite, project.ProjectSpaceVersion);
    }

    private async Task<ProjectSpaceTransferResult> DownloadToFileAsync(
        FbProjectResult metadata,
        string file,
        bool overwrite,
        int? version = null)
    {
        foreach (var candidate in new[] { file, Path.ChangeExtension(file, ".fbdeps"), Path.ChangeExtension(file, ".fblocaldata") })
        {
            if (System.IO.File.Exists(candidate) && !overwrite)
                throw new IOException($"File already exists: {candidate}. Use --overwrite to replace the local copy.");
        }

        var project = await FlowBloxProject.FromProjectSpaceGuidAsync(metadata.Guid, version, _token, _api);
        RegisterForSerialization(project);
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        project.Save(file);
        var result = Result(metadata, file);
        result.Revision = project.State.BaselineRevision;
        result.UpdatedAt = project.State.BaselineUpdatedAt;
        return result;
    }

    public async Task<ProjectSpaceTransferResult> UploadAsync(
        string file,
        bool createNew,
        string? description,
        FbProjectVisibility? visibility,
        FbProjectClassification? classification = null)
    {
        file = Path.GetFullPath(file);
        var project = FlowBloxProject.FromFile(file);
        if (project.ProjectSpaceVersion.HasValue && !createNew)
            throw new InvalidOperationException("A stable Project Space version cannot be updated. Use --new to save it as a new project.");
        var guid = project.ProjectSpaceGuid;
        if (!createNew && !string.IsNullOrWhiteSpace(guid)
            && !string.Equals(project.ProjectSpaceEndpointUri?.TrimEnd('/'), _api.BaseUrl.TrimEnd('/'), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The project is bound to a different Project Space endpoint. Use --new to create a separate project.");

        var existing = !createNew && !string.IsNullOrWhiteSpace(guid) ? await GetMetadataAsync(guid) : null;
        var effectiveDescription = project.UseProjectDescriptionForProjectSpace
            ? project.ProjectDescription
            : description ?? existing?.Description;
        if (string.IsNullOrWhiteSpace(project.ProjectName) || string.IsNullOrWhiteSpace(effectiveDescription))
            throw new InvalidOperationException("Project name and description are required. Set ProjectDescription or provide --description when UseProjectDescriptionForProjectSpace is false.");
        if (description != null && project.UseProjectDescriptionForProjectSpace)
            throw new InvalidOperationException("--description requires UseProjectDescriptionForProjectSpace=false. Otherwise the project's description is used.");

        RegisterForSerialization(project);
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        if (createNew && !string.IsNullOrWhiteSpace(guid))
            project.ProjectGuid = Guid.NewGuid();
        var content = project.CreateProjectSpaceZipBase64();
        var effectiveVisibility = visibility ?? existing?.Visibility ?? FbProjectVisibility.Private;
        var submittedFingerprint = project.CreateStateFingerprint();
        FlowBloxWebApiService.ApiResponse committed;
        if (existing == null)
        {
            var response = await _api.CreateProjectAsync(_token, new FbProjectCreateRequest
            {
                Classification = classification ?? FbProjectClassification.Solution,
                Name = project.ProjectName,
                Description = effectiveDescription,
                Visibility = effectiveVisibility,
                ContentBase64 = content
            });
            RequireSuccess(response);
            if (!Guid.TryParse(response.ProjectGuid, out _))
                throw new InvalidDataException("Project Space did not return a valid project GUID after upload.");
            guid = response.ProjectGuid;
            committed = response;
        }
        else
        {
            var response = await _api.UpdateProjectAsync(_token, new FbProjectChangeRequest
            {
                Classification = classification,
                ExpectedRevision = project.State.BaselineRevision,
                ProjectGuid = guid,
                Name = project.ProjectName,
                Description = effectiveDescription,
                Visibility = effectiveVisibility,
                ContentBase64 = content
            });
            RequireSuccess(response);
            committed = response;
        }

        project.ProjectSpaceGuid = guid;
        project.ProjectSpaceEndpointUri = _api.BaseUrl;
        project.ProjectSpaceVersion = null;
        project.State.AcknowledgePublication(submittedFingerprint, committed.Revision, committed.UpdatedAt);
        project.Save(file);
        return new ProjectSpaceTransferResult
        {
            Revision = committed.Revision,
            UpdatedAt = committed.UpdatedAt,
            ProjectSpaceGuid = guid,
            Name = project.ProjectName,
            Description = effectiveDescription,
            Visibility = effectiveVisibility,
            File = file
        };
    }

    private async Task<FbProjectResult> GetMetadataAsync(string guid)
    {
        if (!Guid.TryParse(guid, out _))
            throw new ArgumentException("A valid Project Space GUID is required.");
        var response = await _api.GetProjectAsync(new FbProjectRequest { Guid = guid }, _token);
        RequireSuccess(response);
        return response.ResultObject ?? throw new InvalidDataException("Project Space returned no project metadata.");
    }

    private static void RegisterForSerialization(FlowBloxProject project)
    {
        // Register the imported graph only; OnProjectLoaded also writes input files and invokes component hooks.
        foreach (var block in project.FlowBlocks ?? new())
            project.FlowBloxRegistry.RegisterFlowBlock(block);
        foreach (var managedObject in project.ManagedObjects ?? new())
            project.FlowBloxRegistry.Register(managedObject);
        foreach (var field in project.UserFields ?? new())
            project.FlowBloxRegistry.Register(field);
    }

    private static ProjectSpaceTransferResult Result(FbProjectResult metadata, string file) => new()
    {
        ProjectSpaceGuid = metadata.Guid,
        Name = metadata.Name,
        Description = metadata.Description,
        Visibility = metadata.Visibility,
        File = file
    };

    private static void RequireSuccess(FlowBloxWebApiService.ApiResponse? response)
    {
        if (response?.Success != true)
            throw new ProjectSpaceRequestException(response);
    }
}

using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;

namespace FlowBlox.Core.Util.Projects.SubFlows;

public static class SubFlowPublisher
{
    public static void SaveLocally(FlowBloxProject project, bool registerDetachedProject)
    {
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        if (registerDetachedProject)
            ProjectSpaceTools.RegisterForSerialization(project);
        project.Save(project.ProjectFilePath);
    }

    public static async Task<FlowBloxWebApiService.ApiResponse> PublishAsync(
        FlowBloxProject project,
        FlowBloxWebApiService api,
        string token,
        bool isRoot,
        bool registerDetachedProject)
    {
        if (project.ProjectSpaceVersion.HasValue)
            throw new InvalidOperationException("A stable Project Space version cannot be updated.");

        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        if (registerDetachedProject)
            ProjectSpaceTools.RegisterForSerialization(project);
        var save = new ProjectSpaceSaveService(api, token);
        if (!string.IsNullOrWhiteSpace(project.ProjectSpaceGuid))
        {
            return await save.UpdateAsync(project, project.ProjectSpaceGuid, new FbProjectChangeRequest
            {
                Name = project.ProjectName,
                Description = project.UseProjectDescriptionForProjectSpace ? project.ProjectDescription : null
            });
        }

        return await save.CreateAsync(project, new FbProjectCreateRequest
        {
            Name = project.ProjectName,
            Description = project.ProjectDescription,
            Classification = isRoot ? FbProjectClassification.Solution : FbProjectClassification.Function,
            Visibility = FbProjectVisibility.Private
        });
    }

    public static void LinkCaller(
        FlowBloxProject caller,
        IEnumerable<SubFlowReference> calls,
        string guid,
        Action? saveCaller = null)
    {
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(caller.FlowBloxRegistry);
        var blocks = calls.Select(call => FindLocalCall(caller, call)).ToArray();
        var undo = new Stack<Action>();
        try
        {
            foreach (var block in blocks)
                SetProjectSpaceReference(block, guid, undo);

            saveCaller?.Invoke();
        }
        catch
        {
            foreach (var restore in undo)
                restore();
            throw;
        }
    }

    private static ExecuteProjectFlowBlock FindLocalCall(FlowBloxProject caller, SubFlowReference expectedCall)
    {
        var blockName = expectedCall.BlockName;
        var callerBlocks = FlowBloxInputFileInheritance.GetExecuteProjects(caller);
        var block = callerBlocks.SingleOrDefault(candidate =>
            string.Equals(candidate.Name, blockName, StringComparison.Ordinal));

        if (block == null)
            throw new InvalidOperationException($"Execute Project block '{blockName}' was not found in '{caller.ProjectName}'.");

        var currentCall = SubFlowDefinitionReader.CreateReference(
            guidValue: block.ProjectSpaceGuid,
            file: block.ProjectFile,
            source: block.VersionSource,
            version: block.ProjectSpaceVersion,
            blockName: blockName,
            parentGuid: caller.ProjectGuid.ToString("N"),
            callerVersion: caller.ProjectSpaceVersion,
            projectDirectory: caller.ProjectDirectory,
            endpoint: expectedCall.Endpoint);

        var pointsToExpectedFile = string.Equals(
            currentCall.FilePath,
            expectedCall.FilePath,
            StringComparison.OrdinalIgnoreCase);

        if (currentCall.IsRemote || !pointsToExpectedFile)
            throw new InvalidOperationException("The local project reference changed after the check-in list was loaded.");

        return block;
    }

    private static void SetProjectSpaceReference(ExecuteProjectFlowBlock block, string guid, Stack<Action> undo)
    {
        var oldFile = block.ProjectFile;
        var oldGuid = block.ProjectSpaceGuid;
        var oldVersion = block.ProjectSpaceVersion;
        var oldSource = block.ConfiguredVersionSource;
        var versionProperty = nameof(ExecuteProjectFlowBlock.ProjectSpaceVersion);
        var hadField = block.PropertySelectedFieldMap.TryGetValue(versionProperty, out var oldField);
        undo.Push(() =>
        {
            block.ProjectFile = oldFile;
            block.ProjectSpaceVersion = oldVersion;
            block.ConfiguredVersionSource = oldSource;
            if (hadField)
                block.PropertySelectedFieldMap[versionProperty] = oldField;
            block.ProjectSpaceGuid = oldGuid;
        });

        block.ProjectFile = null;
        block.ProjectSpaceVersion = null;
        block.VersionSource = ProjectSpaceVersionSource.LatestStableOrWorking;
        block.PropertySelectedFieldMap.Remove(versionProperty);
        block.ProjectSpaceGuid = guid;
    }
}

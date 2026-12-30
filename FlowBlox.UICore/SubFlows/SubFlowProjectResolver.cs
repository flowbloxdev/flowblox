using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using System.IO;
using System.Collections.Concurrent;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowProjectResolver
{
    private readonly ConcurrentDictionary<string, FlowBloxWebApiService> _apis = new(StringComparer.OrdinalIgnoreCase);
    private FlowBloxWebApiService Api(string endpoint) => _apis.GetOrAdd(endpoint, value => new FlowBloxWebApiService(value));
    public static string DefaultEndpoint => FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value;

    public SubFlowProject FromProject(FlowBloxProject project)
    {
        var endpoint = string.IsNullOrWhiteSpace(project.ProjectSpaceEndpointUri) ? DefaultEndpoint : project.ProjectSpaceEndpointUri;
        var blocks = ReferenceEquals(project, FlowBloxProjectManager.Instance.ActiveProject)
            ? project.FlowBloxRegistry.GetFlowBlocks()
            : project.FlowBlocks ?? project.FlowBloxRegistry.GetFlowBlocks();
        var children = blocks.OfType<ExecuteProjectFlowBlock>()
            .Select(block => GetReference(block, project, endpoint))
            .ToList();
        return new SubFlowProject
        {
            Reference = SubFlowReference.ForProject(project),
            Name = project.ProjectName,
            Description = project.ProjectDescription ?? string.Empty,
            Notice = project.Notice ?? string.Empty,
            Children = children
        };
    }

    public async Task<SubFlowProject> LoadAsync(SubFlowReference reference)
    {
        try
        {
            if (reference.IsRemote)
            {
                var api = Api(reference.Endpoint);
                var response = await api.GetProjectAsync(new FbProjectRequest { Guid = reference.ProjectGuid, Version = reference.Version },
                    FlowBloxAccountManager.Instance.GetUserToken(reference.Endpoint)).ConfigureAwait(false);
                if (!response.Success || response.ResultObject == null)
                    return Unavailable(reference);

                var project = response.ResultObject;
                return new SubFlowProject
                {
                    Reference = reference,
                    Name = project.Name,
                    Description = project.Description ?? string.Empty,
                    SpaceProject = project,
                    MetadataUnavailable = project.SubFlowGuids == null,
                    Children = (project.SubFlowGuids ?? []).Select(guid => new SubFlowReference
                    {
                        ProjectGuid = guid,
                        Endpoint = reference.Endpoint
                    }).ToList()
                };
            }

            if (string.IsNullOrWhiteSpace(reference.FilePath))
                return Unavailable(reference);

            var local = await Task.Run(() => FlowBloxProject.FromFile(reference.FilePath)).ConfigureAwait(false);
            return FromProject(local);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to resolve a subflow project.", exception);
            return Unavailable(reference);
        }
    }

    public async Task<FlowBloxProject> LoadNoticeAsync(SubFlowProject project)
    {
        var reference = project.Reference;
        if (!reference.IsRemote)
            return new FlowBloxProject { ProjectName = project.Name, Notice = project.Notice };

        var api = Api(reference.Endpoint);
        return await FlowBloxProject.FromProjectSpaceGuidAsync(reference.ProjectGuid, reference.Version,
            FlowBloxAccountManager.Instance.GetUserToken(reference.Endpoint), api).ConfigureAwait(false);
    }

    private static SubFlowReference GetReference(ExecuteProjectFlowBlock block, FlowBloxProject project, string endpoint)
    {
        if (Guid.TryParse(block.ProjectSpaceGuid, out var guid))
            return new SubFlowReference
            {
                ProjectGuid = guid.ToString("N"),
                Version = block.ProjectSpaceVersion,
                Endpoint = endpoint
            };

        if (string.IsNullOrWhiteSpace(block.ProjectSpaceGuid) && !string.IsNullOrWhiteSpace(block.ProjectFile))
        {
            var file = block.ProjectFile.Replace("${ProjectDir}", project.ProjectDirectory, StringComparison.OrdinalIgnoreCase)
                .Replace("$Project::Directory", project.ProjectDirectory, StringComparison.OrdinalIgnoreCase);
            if (!file.Contains('$'))
                return new SubFlowReference { FilePath = IOUtil.GetFullPath(file, string.IsNullOrEmpty(project.ProjectDirectory) ? Environment.CurrentDirectory : project.ProjectDirectory) };
        }

        return new SubFlowReference { DynamicName = project.ProjectGuid.ToString("N") + ":" + block.Name };
    }

    private static SubFlowProject Unavailable(SubFlowReference reference) => new()
    {
        Reference = reference,
        IsUnavailable = true,
        Name = reference.IsRemote ? reference.ProjectGuid : Path.GetFileName(reference.FilePath)
    };
}

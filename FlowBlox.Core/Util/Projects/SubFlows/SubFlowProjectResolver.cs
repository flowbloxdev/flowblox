using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Projects;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowProjectResolver
{
    private readonly ConcurrentDictionary<string, FlowBloxWebApiService> _apis = new(StringComparer.OrdinalIgnoreCase);
    private FlowBloxWebApiService Api(string endpoint) => _apis.GetOrAdd(endpoint, value => new FlowBloxWebApiService(value));
    public static string DefaultEndpoint => FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value;
    public static int MaximumProjects => ReadLimit("Projects.SubFlows.MaxProjects", 50);
    public static int MaximumDepth => ReadLimit("Projects.SubFlows.MaxDepth", 5);

    public Task<SubFlowGraph> LoadGraphAsync(
        SubFlowReference reference,
        FlowBloxProject? liveProject = null,
        bool reload = false)
    {
        var maximum = MaximumProjects;
        var depth = MaximumDepth;
        if (liveProject != null)
        {
            // Unsaved call settings and in-memory overrides belong to the editor session.
            var overrides = new Dictionary<string, ProjectSpaceDependencyOverride>(liveProject.ProjectSpaceDependencyOverrides);
            return BuildGraphAsync(FromProject(liveProject, overrides), overrides, true, maximum, depth);
        }

        var account = FlowBloxAccountManager.Instance.GetUserToken(reference.Endpoint) ?? string.Empty;
        var scope = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(account)));
        var key = $"{reference.Key}|{scope}|{maximum}|{depth}";
        return SubFlowGraphCache.Instance.GetAsync(key,
            async () => await BuildGraphAsync(await LoadAsync(reference).ConfigureAwait(false), null, false, maximum, depth)
                .ConfigureAwait(false), reload);
    }

    public async Task<SubFlowGraph> LoadPublicationGraphAsync(FlowBloxProject project)
    {
        var active = FromProject(project);
        var directory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsProjectDir).Value;
        var workingCopies = await Task.Run(() => ProjectShortcut.ReadFiles(LocalProjectFiles.Enumerate(directory))
            .Where(shortcut => !shortcut.ProjectSpaceVersion.HasValue).ToArray()).ConfigureAwait(false);
        var root = new SubFlowProject
        {
            Reference = active.Reference,
            Name = active.Name,
            Description = active.Description,
            Children = PublicationCalls(active.Children)
        };
        return await new SubFlowGraphBuilder(reference => LoadForPublicationAsync(reference, workingCopies))
            .BuildAsync(root, MaximumProjects, MaximumDepth).ConfigureAwait(false);
    }

    private async Task<SubFlowProject> LoadForPublicationAsync(SubFlowReference reference, IReadOnlyList<ProjectShortcut> workingCopies)
    {
        var file = PublicationFile(reference, workingCopies);
        if (file == null)
            return new SubFlowProject
            {
                Reference = reference,
                Name = string.IsNullOrWhiteSpace(reference.BlockName) ? reference.ProjectGuid : reference.BlockName,
                ResolvedVersion = reference.Version
            };
        try
        {
            var local = await ReadLocalAsync(reference, file).ConfigureAwait(false);
            return new SubFlowProject
            {
                Reference = reference,
                Name = local.Name,
                Description = local.Description,
                Notice = local.Notice,
                ResolvedVersion = local.ResolvedVersion,
                LocalWorkingFile = file,
                Children = PublicationCalls(local.Children)
            };
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to read a local subflow for publication.", exception);
            return Unavailable(reference);
        }
    }

    private static IReadOnlyList<SubFlowReference> PublicationCalls(IEnumerable<SubFlowReference> references) =>
        references.Where(reference => reference.IsRemote || File.Exists(reference.FilePath)).ToArray();

    private static string? PublicationFile(SubFlowReference reference, IReadOnlyList<ProjectShortcut> workingCopies)
    {
        if (!reference.IsRemote)
            return File.Exists(reference.FilePath) ? reference.FilePath : null;
        if (reference.VersionSource == ProjectSpaceVersionSource.Manual || reference.Version.HasValue)
            return null;

        var target = new ProjectShortcut { ProjectSpaceGuid = reference.ProjectGuid, ApiEndpoint = reference.Endpoint };
        var matches = target.FindLocalVariants(workingCopies);
        return matches.Count == 1 ? matches[0].ProjectFile : null;
    }

    public Task<SubFlowGraph> LoadSavedGraphAsync(
        string file,
        string definition,
        string? metadata,
        IReadOnlyDictionary<string, ProjectSpaceDependencyOverride> overrides,
        bool reload = false)
    {
        var json = JObject.Parse(definition);
        var localData = metadata == null ? null : JObject.Parse(metadata);
        var endpoint = GetEndpoint(localData);
        var reference = new SubFlowReference { FilePath = file, Endpoint = endpoint };
        var root = ReadLocal(reference, file, json, localData, overrides);
        var maximum = MaximumProjects;
        var depth = MaximumDepth;
        var account = FlowBloxAccountManager.Instance.GetUserToken(endpoint) ?? string.Empty;
        var signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join('\0', definition, metadata, account))));
        var key = $"{reference.Key}|saved|{signature}|{maximum}|{depth}";
        return SubFlowGraphCache.Instance.GetAsync(key,
            () => BuildGraphAsync(root, overrides, true, maximum, depth), reload);
    }

    private Task<SubFlowGraph> BuildGraphAsync(
        SubFlowProject root,
        IReadOnlyDictionary<string, ProjectSpaceDependencyOverride>? overrides,
        bool readConfiguredReferences,
        int maximum,
        int depth) =>
        new SubFlowGraphBuilder(reference => LoadAsync(reference, overrides, readConfiguredReferences))
            .BuildAsync(root, maximum, depth, overrides?.Keys);

    private static int ReadLimit(string name, int fallback) =>
        int.TryParse(FlowBloxOptions.GetOptionInstance().GetOption(name).Value, out var value)
            ? Math.Max(0, value)
            : fallback;

    public SubFlowProject FromProject(FlowBloxProject project, IReadOnlyDictionary<string, ProjectSpaceDependencyOverride>? overrides = null)
    {
        var endpoint = string.IsNullOrWhiteSpace(project.ProjectSpaceEndpointUri) ? DefaultEndpoint : project.ProjectSpaceEndpointUri;
        var children = FlowBloxInputFileInheritance.GetExecuteProjects(project)
            .Select(block => SubFlowDefinitionReader.CreateReference(
                block.ProjectSpaceGuid, block.ProjectFile, block.VersionSource, block.ProjectSpaceVersion,
                block.Name, project.ProjectGuid.ToString("N"), project.ProjectSpaceVersion, project.ProjectDirectory, endpoint))
            .ToList();
        return new SubFlowProject
        {
            Reference = SubFlowReference.ForProject(project),
            Name = project.ProjectName,
            Description = project.ProjectDescription ?? string.Empty,
            Notice = project.Notice ?? string.Empty,
            Children = ApplyOverrides(children, overrides)
        };
    }

    public async Task<SubFlowProject> LoadAsync(
        SubFlowReference reference,
        IReadOnlyDictionary<string, ProjectSpaceDependencyOverride>? overrides = null,
        bool readConfiguredReferences = false)
    {
        try
        {
            if (reference.IsRemote)
            {
                var temporary = reference.Override;
                var localWorkingFile = temporary?.ResolveLocalWorkingFile(reference.Endpoint, reference.ProjectGuid);
                var api = Api(reference.Endpoint);
                var token = FlowBloxAccountManager.Instance.GetUserToken(reference.Endpoint);
                var response = await api.GetProjectAsync(new FbProjectRequest { Guid = reference.ProjectGuid }, token).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(localWorkingFile))
                {
                    var local = await ReadLocalAsync(reference, localWorkingFile, overrides).ConfigureAwait(false);
                    return new SubFlowProject
                    {
                        Reference = reference,
                        Name = local.Name,
                        Description = local.Description,
                        Notice = local.Notice,
                        SpaceProject = response.ResultObject,
                        LocalWorkingFile = localWorkingFile,
                        Children = local.Children
                    };
                }

                if (!response.Success || response.ResultObject == null)
                    return Unavailable(reference);

                var project = response.ResultObject;
                var source = temporary?.Source ?? reference.VersionSource;
                var version = source switch
                {
                    ProjectSpaceVersionSource.LatestStableOrWorking => ProjectSpaceVersionResolver.LatestStable(project)?.VersionNumber,
                    ProjectSpaceVersionSource.Working => null,
                    _ => temporary?.Version ?? reference.Version
                };
                IReadOnlyList<SubFlowReference> children;
                var metadataUnavailable = false;
                if (source == ProjectSpaceVersionSource.Manual && !version.HasValue)
                {
                    children = [];
                    metadataUnavailable = true;
                }
                else if (readConfiguredReferences && !version.HasValue && project.SubFlowGuids?.Count == 0)
                {
                    children = [];
                }
                else if (readConfiguredReferences)
                {
                    try
                    {
                        var definition = await FlowBloxProject.ReadProjectSpaceDefinitionJsonAsync(
                            reference.ProjectGuid, version, token, api, project).ConfigureAwait(false);
                        children = SubFlowDefinitionReader.ReadReferences(JObject.Parse(definition), null, reference.Endpoint, version);
                    }
                    catch (Exception exception)
                    {
                        FlowBloxLogManager.Instance.GetLogger().Warn("Failed to read configured references for the subflow graph.", exception);
                        children = GetServerReferences(project, reference.Endpoint);
                        metadataUnavailable = true;
                    }
                }
                else
                {
                    if (version.HasValue)
                    {
                        var versionMetadata = await api.GetProjectAsync(new FbProjectRequest
                        {
                            Guid = reference.ProjectGuid,
                            Version = version
                        }, token).ConfigureAwait(false);
                        if (!versionMetadata.Success || versionMetadata.ResultObject == null)
                            return Unavailable(reference);

                        project = versionMetadata.ResultObject;
                    }
                    children = GetServerReferences(project, reference.Endpoint);
                    metadataUnavailable = project.SubFlowGuids == null;
                }

                return new SubFlowProject
                {
                    Reference = reference,
                    Name = project.Name,
                    Description = project.Description ?? string.Empty,
                    SpaceProject = project,
                    ResolvedVersion = version,
                    MetadataUnavailable = metadataUnavailable,
                    Children = ApplyOverrides(children, overrides)
                };
            }

            if (string.IsNullOrWhiteSpace(reference.FilePath))
                return Unavailable(reference);

            return await ReadLocalAsync(reference, reference.FilePath, overrides).ConfigureAwait(false);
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
        if (!string.IsNullOrWhiteSpace(project.LocalWorkingFile))
        {
            var local = await ReadLocalAsync(reference, project.LocalWorkingFile);
            return new FlowBloxProject { ProjectName = local.Name, Notice = local.Notice };
        }

        if (!reference.IsRemote)
            return new FlowBloxProject { ProjectName = project.Name, Notice = project.Notice };

        var api = Api(reference.Endpoint);
        return await FlowBloxProject.FromProjectSpaceGuidAsync(reference.ProjectGuid, project.ResolvedVersion,
            FlowBloxAccountManager.Instance.GetUserToken(reference.Endpoint), api).ConfigureAwait(false);
    }

    private static IReadOnlyList<SubFlowReference> GetServerReferences(FbProjectResult project, string endpoint) =>
        (project.SubFlowGuids ?? []).Where(guid => Guid.TryParse(guid, out _)).Select(guid => new SubFlowReference
        {
            ProjectGuid = guid,
            Endpoint = endpoint
        }).ToArray();

    private static async Task<SubFlowProject> ReadLocalAsync(
        SubFlowReference reference,
        string file,
        IReadOnlyDictionary<string, ProjectSpaceDependencyOverride>? overrides = null)
    {
        var json = JObject.Parse(await File.ReadAllTextAsync(file).ConfigureAwait(false));
        var metadataFile = Path.ChangeExtension(file, ".fblocaldata");
        var localData = File.Exists(metadataFile)
            ? JObject.Parse(await File.ReadAllTextAsync(metadataFile).ConfigureAwait(false))
            : null;
        return ReadLocal(reference, file, json, localData, overrides);
    }

    private static SubFlowProject ReadLocal(
        SubFlowReference reference,
        string file,
        JObject json,
        JObject? localData,
        IReadOnlyDictionary<string, ProjectSpaceDependencyOverride>? overrides)
    {
        var endpoint = GetEndpoint(localData);
        var callerVersion = localData?.Value<int?>("ProjectSpaceVersion");
        return new SubFlowProject
        {
            Reference = reference,
            Name = json.Value<string>("ProjectName") ?? Path.GetFileNameWithoutExtension(file),
            Description = json.Value<string>("ProjectDescription") ?? string.Empty,
            Notice = json.Value<string>("Notice") ?? string.Empty,
            ResolvedVersion = callerVersion,
            Children = ApplyOverrides(SubFlowDefinitionReader.ReadReferences(json, Path.GetDirectoryName(file), endpoint, callerVersion), overrides)
        };
    }

    private static string GetEndpoint(JObject? metadata)
    {
        var endpoint = metadata?.Value<string>("ProjectSpaceEndpointUri");
        return string.IsNullOrWhiteSpace(endpoint) ? DefaultEndpoint : endpoint;
    }

    private static IReadOnlyList<SubFlowReference> ApplyOverrides(
        IReadOnlyList<SubFlowReference> references,
        IReadOnlyDictionary<string, ProjectSpaceDependencyOverride>? overrides)
    {
        if (overrides == null)
            return references;

        foreach (var reference in references)
        {
            if (reference.OverrideKey is string key)
                reference.Override = overrides.GetValueOrDefault(key);
        }

        return references;
    }

    private static SubFlowProject Unavailable(SubFlowReference reference) => new()
    {
        Reference = reference,
        IsUnavailable = true,
        Name = reference.IsRemote ? reference.ProjectGuid : Path.GetFileName(reference.FilePath)
    };
}

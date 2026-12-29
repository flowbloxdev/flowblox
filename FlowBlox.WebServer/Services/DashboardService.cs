using System.Security.Cryptography;
using System.Text;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Projects;
using FlowBlox.Core.Util.DistributedData;
using FlowBlox.Core.Util.Vault;
using FlowBlox.WebServer.Models;
using Newtonsoft.Json.Linq;

namespace FlowBlox.WebServer.Services;

/// <summary>Shares the desktop catalog and isolated runner contract; never accepts a client-supplied project path.</summary>
public sealed class DashboardService(ILogger<DashboardService> logger)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyList<WebProject> _projects = [];
    public IReadOnlyList<WebProject> Projects => _projects;
    public ProjectExecutions Executions => ProjectExecutions.Instance;
    public ProjectInputConfigurations InputConfigurations => ProjectInputConfigurations.Instance;

    public async Task RefreshProjectsAsync()
    {
        await _gate.WaitAsync();
        try
        {
            var projects = new List<WebProject>();
            var directory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsProjectDir)?.Value;
            if (Directory.Exists(directory))
            {
                var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint };
                foreach (var file in Directory.EnumerateFiles(directory, "*.fbprj", options))
                {
                    try { AddProject(projects, ProjectShortcut.FromFile(file), "Local"); }
                    catch (Exception exception) { logger.LogWarning(exception, "Could not read local project metadata."); }
                }
            }
            if (File.Exists(GlobalPaths.RecentProjectsPath))
            {
                foreach (var item in JArray.Parse(await File.ReadAllTextAsync(GlobalPaths.RecentProjectsPath)))
                {
                    var shortcut = new ProjectShortcut
                    {
                        Name = item.Value<string>("ProjectName") ?? string.Empty,
                        ProjectFile = item.Value<string>("ProjectFilePath") ?? string.Empty,
                        ProjectSpaceGuid = item.Value<string>("ProjectSpaceGuid") ?? string.Empty,
                        ApiEndpoint = item.Value<string>("ApiEndpoint") ?? string.Empty
                    };
                    if (!string.IsNullOrEmpty(shortcut.ProjectFile) && !File.Exists(shortcut.ProjectFile))
                        continue;
                    AddProject(projects, shortcut, "Loaded");
                }
            }
            foreach (var shortcut in ProjectSpaceFavorites.Instance.GetAll())
                AddProject(projects, shortcut, "Favorites");
            _projects = projects.OrderBy(project => project.Shortcut.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            try
            {
                var endpoint = ProjectShortcut.CurrentApiEndpoint;
                var token = FlowBloxAccountManager.Instance.GetUserToken(endpoint);
                if (!string.IsNullOrEmpty(token))
                {
                    var response = await new FlowBloxWebApiService(endpoint).GetProjectsAsync(userToken: token, mine: true)
                        .WaitAsync(TimeSpan.FromSeconds(15));
                    if (response.Success && response.ResultObject != null)
                        foreach (var project in response.ResultObject)
                            AddProject(projects, new ProjectShortcut { Name = project.Name, ProjectSpaceGuid = project.Guid, ApiEndpoint = endpoint }, "ProjectSpace");
                }
            }
            catch (Exception exception) { logger.LogWarning(exception, "Could not refresh Project Space catalog."); }
            _projects = projects.OrderBy(project => project.Shortcut.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        finally { _gate.Release(); }
    }

    public IReadOnlyList<ProjectOutputDirectoryChoice> GetOutputDirectoryChoices()
    {
        return ProjectOutputDirectoryChoice.Create(Projects.Select(project => project.Shortcut.Name))
            .Where(choice => Directory.Exists(GetOutputDirectory(choice.ProjectName)))
            .ToList();
    }

    public IReadOnlyList<ProjectArtifactEntry> GetOutputSubdirectories(string projectName)
    {
        if (!Projects.Any(project => string.Equals(project.Shortcut.Name, projectName, StringComparison.Ordinal)))
            throw new InvalidOperationException("The selected output project is not in the dashboard catalog.");

        var directory = GetOutputDirectory(projectName);
        return new ProjectArtifacts(directory).ListDirectories();
    }

    private static string GetOutputDirectory(string projectName)
    {
        var baseDirectory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsOutputDir)?.Value;
        if (string.IsNullOrWhiteSpace(baseDirectory))
            return string.Empty;

        return Path.Combine(baseDirectory, IOUtil.GetValidFileName(projectName).Trim());
    }

    private static void AddProject(List<WebProject> projects, ProjectShortcut shortcut, string group)
    {
        if (DistributedDataCatalog.IsDistributedDataPath(shortcut.ProjectFile))
            return;
        if (string.IsNullOrEmpty(shortcut.ProjectFile) && string.IsNullOrEmpty(shortcut.ProjectSpaceGuid))
            return;
        if (string.IsNullOrEmpty(shortcut.ProjectFile) && string.IsNullOrEmpty(shortcut.ApiEndpoint))
            shortcut.ApiEndpoint = ProjectShortcut.CurrentApiEndpoint;
        var identity = !string.IsNullOrEmpty(shortcut.ProjectFile)
            ? Path.GetFullPath(shortcut.ProjectFile).ToUpperInvariant()
            : shortcut.ApiEndpoint.TrimEnd('/').ToUpperInvariant() + "/" + shortcut.ProjectSpaceGuid.ToUpperInvariant();
        var id = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)))[..24];
        var existingIndex = projects.FindIndex(project => project.Id == id);
        if (existingIndex < 0)
            projects.Add(new WebProject(id, shortcut, group));
        else if (group == "Favorites")
            projects[existingIndex] = new WebProject(id, shortcut, group);
    }

    public WebProject GetProject(string id) => Projects.SingleOrDefault(project => project.Id == id)
        ?? throw new KeyNotFoundException("Project was not found in the dashboard catalog.");

    public async Task<ProjectForm> LoadFormAsync(string id)
    {
        var project = await GetProject(id).Shortcut.LoadAsync();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        FlowBloxProjectManager.Instance.InitializeScopedProject(project);
        try
        {
            var fields = project.FlowBloxRegistry.GetUserFields(UserFieldTypes.Input);
            return new ProjectForm
            {
                SessionGuid = project.EnableSessions 
                    ? Guid.NewGuid() 
                    : null,
                ProjectGuid = project.ProjectGuid,
                Description = project.ProjectDescription ?? string.Empty,
                Notice = project.Notice ?? string.Empty,
                InputDirectory = project.ProjectInputDirectory,
                OutputDirectory = project.ProjectOutputDirectory,
                Fields = fields,
                FieldReferences = project.GetProjectPropertyElements()
                    .Select(property => new FieldReferenceOption { Name = property.Key, Group = "ProjectFields", Reference = "$Project::" + property.Key })
                    .Concat(AvailableOptions.Select(option => new FieldReferenceOption { Name = option.Name, Group = "Options", Reference = "$Options::" + option.Name }))
                    .Concat(FlowBloxVault.GetReferences().Select(entry => new FieldReferenceOption { Name = entry.Name, Group = "Vault", Reference = entry.Reference }))
                    .ToList(),
                Values = ProjectMetadataReader.Read(project).InputFields.ToDictionary(
                    field => field.Name, field => field.DefaultValue ?? string.Empty, StringComparer.OrdinalIgnoreCase)
            };
        }
        finally { FlowBloxProjectManager.Instance.CloseScopedProject(project); }
    }

    public async Task<ProjectForm> ContinueSessionAsync(string id, Guid executionId)
    {
        var entry = GetExecution(executionId);
        if (!ProjectShortcutIdentity.Matches(entry.Project, GetProject(id).Shortcut) || entry.IsRunning ||
            entry.Request.SessionGuid == null)
            throw new InvalidOperationException("The selected execution cannot be continued.");

        var form = await LoadFormAsync(id);
        if (form.SessionGuid == null)
            throw new InvalidOperationException("Sessions are disabled for this project.");

        form.SessionGuid = entry.Request.SessionGuid;
        form.SessionStartedUtc = Executions.GetAll()
            .Where(item => item.Request.SessionGuid == form.SessionGuid)
            .Select(item => item.StartedUtc)
            .DefaultIfEmpty(entry.StartedUtc)
            .Min();

        foreach (var field in form.Fields)
        {
            if (field.AskOnContinuation)
                form.Values[field.Name] = string.Empty;
            else if (entry.Request.UserFields.TryGetValue(field.Name, out var value))
                form.Values[field.Name] = value;
        }

        form.Overrides = new(entry.Request.OptionOverrides, StringComparer.OrdinalIgnoreCase);
        return form;
    }

    public IReadOnlyList<OptionElement> AvailableOptions => FlowBloxOptions.GetOptionInstance().OptionCollection.Values
        .Where(option => !option.SystemOption && option.Type != OptionElement.OptionType.Password && option.IsPlaceholderEnabled)
        .OrderBy(option => option.Name).ToList();

    public async Task<ProjectExecutionEntry> StartAsync(string id, ProjectForm form, DateTimeOffset? expiresUtc = null)
    {
        await _gate.WaitAsync();
        try
        {
            var shortcut = GetProject(id).Shortcut;
            var project = await shortcut.LoadAsync();
            using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
            FlowBloxProjectManager.Instance.InitializeScopedProject(project);
            try
            {
                var fields = project.FlowBloxRegistry.GetUserFields(UserFieldTypes.Input);
                foreach (var field in fields)
                {
                    if (field.IsRequiredAtRuntimeStartup && (!form.Values.TryGetValue(field.Name, out var value) || string.IsNullOrWhiteSpace(value)))
                        throw new InvalidOperationException(field.Name);
                    if (field.GetValueDropDownMode() == FlowBlox.Core.Attributes.DropDownMode.SelectionOnly
                        && form.Values.TryGetValue(field.Name, out var selected) && !string.IsNullOrWhiteSpace(selected)
                        && field.GetPossibleValues().All(item => item.Value != selected))
                        throw new InvalidOperationException(field.Name);
                }
                var allowed = AvailableOptions.Select(option => option.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
                if (form.Overrides.Keys.Any(key => !allowed.Contains(key)))
                    throw new InvalidOperationException("Option override is not available to the web dashboard.");
                var request = new RunnerRequest
                {
                    SessionGuid = project.EnableSessions ? form.SessionGuid : null,
                    UserFields = fields.ToDictionary(field => field.Name, field => form.Values.GetValueOrDefault(field.Name) ?? string.Empty, StringComparer.OrdinalIgnoreCase),
                    OptionOverrides = new(form.Overrides, StringComparer.OrdinalIgnoreCase)
                };
                var input = ResolveDirectory(project, form.Overrides, OptionsConstants.PathsInputDir, project.ProjectInputDirectory);
                var output = ResolveDirectory(project, form.Overrides, OptionsConstants.PathsOutputDir, project.ProjectOutputDirectory);
                if (expiresUtc.HasValue && expiresUtc.Value <= DateTimeOffset.UtcNow)
                    throw new TimeoutException("The integration request expired before runner startup.");
                return Executions.Start(shortcut, project, request, input, output);
            }
            finally { FlowBloxProjectManager.Instance.CloseScopedProject(project); }
        }
        finally { _gate.Release(); }
    }

    private static string ResolveDirectory(FlowBloxProject project, Dictionary<string, string> overrides, string key, string fallback) =>
        overrides.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? Path.Combine(Environment.ExpandEnvironmentVariables(value), IOUtil.GetValidFileName(project.ProjectName).Trim()) : fallback;

    public ProjectExecutionEntry GetExecution(Guid id) => Executions.GetAll().SingleOrDefault(entry => entry.Id == id)
        ?? throw new KeyNotFoundException("Execution history entry was not found.");

    public async Task<ProjectArtifacts> ArtifactsAsync(string projectId, Guid? executionId = null)
    {
        var project = GetProject(projectId);
        if (executionId.HasValue)
        {
            var entry = GetExecution(executionId.Value);
            if (!ProjectShortcutIdentity.Matches(entry.Project, project.Shortcut))
                throw new UnauthorizedAccessException("Execution does not belong to this project.");
            return new ProjectArtifacts(entry.OutputDirectory);
        }
        var form = await LoadFormAsync(projectId);
        return new ProjectArtifacts(form.OutputDirectory);
    }

    public async Task ClearArtifactsAsync(string projectId, Guid? executionId)
    {
        await _gate.WaitAsync();
        try
        {
            var artifacts = await ArtifactsAsync(projectId, executionId);
            Executions.ClearArtifacts(artifacts.RootDirectory);
        }
        finally { _gate.Release(); }
    }

}

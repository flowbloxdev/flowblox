using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Core.Models.Project.Launcher;

public sealed class ProjectShortcut
{
    public string Name { get; set; } = string.Empty;
    public string ProjectFile { get; set; } = string.Empty;
    public string ProjectSpaceGuid { get; set; } = string.Empty;
    public int? ProjectSpaceVersion { get; set; }
    public string ApiEndpoint { get; set; } = string.Empty;

    public static string CurrentApiEndpoint => FlowBloxOptions.GetOptionInstance()
        .GetOption(OptionsConstants.ApiProjectServiceBaseUrl)?.Value ?? string.Empty;

    public static ProjectShortcut FromFile(string path)
    {
        var json = JObject.Parse(File.ReadAllText(path));
        var localDataFile = Path.ChangeExtension(path, ".fblocaldata");
        var localData = File.Exists(localDataFile)
            ? JObject.Parse(File.ReadAllText(localDataFile))
            : new JObject();
        return new ProjectShortcut
        {
            Name = json.Value<string>("ProjectName") ?? Path.GetFileNameWithoutExtension(path),
            ProjectFile = Path.GetFullPath(path),
            ProjectSpaceGuid = localData.Value<string>("ProjectSpaceGuid") ?? string.Empty,
            ProjectSpaceVersion = localData.Value<int?>("ProjectSpaceVersion"),
            ApiEndpoint = localData.Value<string>("ProjectSpaceEndpointUri") ?? string.Empty
        };
    }

    public static IReadOnlyList<ProjectShortcut> ReadFiles(IEnumerable<string> files)
    {
        var projects = new List<ProjectShortcut>();
        foreach (var file in files)
        {
            if (!File.Exists(file))
                continue;

            try
            {
                projects.Add(FromFile(file));
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn($"Failed to read launcher project metadata from '{file}'.", exception);
            }
        }

        return projects.OrderBy(project => project.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public IReadOnlyList<ProjectShortcut> FindLocalVariants(IEnumerable<ProjectShortcut> localProjects)
    {
        if (!string.IsNullOrWhiteSpace(ProjectFile)
            || !Guid.TryParse(ProjectSpaceGuid, out var requestedGuid))
            return Array.Empty<ProjectShortcut>();

        var endpoint = GetEffectiveEndpoint(ApiEndpoint);
        return localProjects
            .Where(project =>
                !string.IsNullOrWhiteSpace(project.ProjectFile)
                && File.Exists(project.ProjectFile)
                && Guid.TryParse(project.ProjectSpaceGuid, out var localGuid)
                && localGuid == requestedGuid
                && string.Equals(GetEffectiveEndpoint(project.ApiEndpoint), endpoint, StringComparison.OrdinalIgnoreCase))
            .OrderBy(project => project.ProjectSpaceVersion.HasValue)
            .ThenByDescending(project => project.ProjectSpaceVersion)
            .ThenByDescending(project => File.GetLastWriteTimeUtc(project.ProjectFile))
            .ThenBy(project => project.ProjectFile, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string GetEffectiveEndpoint(string endpoint) =>
        (string.IsNullOrWhiteSpace(endpoint) ? CurrentApiEndpoint : endpoint).Trim().TrimEnd('/');

    public async Task<FlowBloxProject> LoadAsync()
    {
        if (!string.IsNullOrWhiteSpace(ProjectFile))
            return await Task.Run(() => FlowBloxProject.FromFile(ProjectFile));

        var endpoint = string.IsNullOrWhiteSpace(ApiEndpoint) ? CurrentApiEndpoint : ApiEndpoint;
        var token = FlowBloxAccountManager.Instance.GetUserToken(endpoint);
        return await FlowBloxProject.FromProjectSpaceGuidAsync(
            ProjectSpaceGuid, ProjectSpaceVersion, token, new FlowBloxWebApiService(endpoint));
    }
}

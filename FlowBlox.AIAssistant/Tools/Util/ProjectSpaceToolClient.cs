using System.Net;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Projects;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Util;

internal sealed class ProjectSpaceToolClient
{
    private const string LoginHint = "Private Project Space access requires a current login. Sign in to the configured Project Space endpoint with Remember credentials enabled, then retry with private=true (or visibility=private/all for GetPSProjects).";
    internal const string VersionOptionsHint = "versionSource, projectSpaceVersion and private apply only with projectSpaceGuid.";
    internal const string VersionSourceArgument = "string? (LatestStableOrWorking (default) | Working | Manual)";
    internal const string VersionNumberArgument = "int? (positive stable version number; implies Manual)";

    public FlowBloxWebApiService Api { get; }
    public string Token { get; }

    private ProjectSpaceToolClient(string endpoint, string token)
    {
        Api = new FlowBloxWebApiService(endpoint);
        Token = token;
    }

    public static async Task<ProjectSpaceToolClient> CreateAsync(bool requireLogin)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        var endpoint = options.GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value;

        if (!requireLogin)
            return new ProjectSpaceToolClient(endpoint, string.Empty);

        var accountManager = FlowBloxAccountManager.Instance;
        if (!accountManager.IsLoggedInFor(endpoint))
            await new FlowBloxAutoLoginExecutor().TryAutoLoginAsync().ConfigureAwait(false);

        var token = accountManager.GetUserToken(endpoint);
        if (!accountManager.IsLoggedInFor(endpoint) || string.IsNullOrWhiteSpace(token))
            throw new InvalidOperationException(LoginHint);

        return new ProjectSpaceToolClient(endpoint, token);
    }

    public static IEnumerable<int> StableVersions(FbProjectResult project) =>
        (project.Versions ?? [])
            .Where(version => version.VersionNumber > 0 && version.HasContent != false)
            .Select(version => version.VersionNumber)
            .Distinct()
            .OrderDescending();

    public static async Task<FlowBloxProject> LoadAsync(JObject args, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();

        if (!Guid.TryParse(args.Value<string>("projectSpaceGuid"), out var projectGuid))
            throw new InvalidOperationException("A valid projectSpaceGuid is required.");

        if (!string.IsNullOrWhiteSpace(args.Value<string>("projectFile")))
            throw new InvalidOperationException("Provide either projectFile or projectSpaceGuid, not both.");

        if (args.Property("versionSelection") != null)
            throw new InvalidOperationException("Use versionSource or projectSpaceVersion to select the project version.");

        var requestedVersion = args.Value<int?>("projectSpaceVersion");
        var versionSource = ResolveVersionSource(args.Value<string>("versionSource"), requestedVersion);
        var requiresLogin = args.Value<bool?>("private") ?? false;

        var client = await CreateAsync(requiresLogin).ConfigureAwait(false);
        var projectSpaceGuid = projectGuid.ToString("N");
        var request = new FbProjectRequest { Guid = projectSpaceGuid };
        var response = await client.Api.GetProjectAsync(request, client.Token, ct).ConfigureAwait(false);
        RequireSuccess(response);

        var metadata = response.ResultObject ??
            throw new InvalidOperationException("Project Space returned no project metadata.");

        if (requestedVersion is int stableVersion && !StableVersions(metadata).Contains(stableVersion))
            throw new InvalidOperationException($"Stable project version {stableVersion} was not found.");

        var resolvedVersion = versionSource == ProjectSpaceVersionSource.LatestStableOrWorking
            ? ProjectSpaceVersionResolver.LatestStable(metadata)?.VersionNumber
            : requestedVersion;

        using var extensionLoading = new DisableExtensionLoading();
        var project = await FlowBloxProject.FromProjectSpaceGuidAsync(
            projectSpaceGuid,
            resolvedVersion,
            client.Token,
            client.Api).ConfigureAwait(false);

        ct.ThrowIfCancellationRequested();
        return project;
    }

    private static ProjectSpaceVersionSource ResolveVersionSource(string? value, int? requestedVersion)
    {
        if (requestedVersion is <= 0)
            throw new InvalidOperationException("projectSpaceVersion must be a positive stable version number.");

        if (string.IsNullOrWhiteSpace(value))
        {
            return requestedVersion.HasValue
                ? ProjectSpaceVersionSource.Manual
                : ProjectSpaceVersionSource.LatestStableOrWorking;
        }

        // Enum.TryParse also accepts numeric values. The tool API expects a named version source.
        var isNamedSource = Enum.TryParse<ProjectSpaceVersionSource>(value, ignoreCase: true, out var source) &&
            Enum.IsDefined(source) &&
            string.Equals(source.ToString(), value, StringComparison.OrdinalIgnoreCase);
        if (!isNamedSource)
            throw new InvalidOperationException("versionSource must be LatestStableOrWorking, Working or Manual.");

        var requiresVersionNumber = source == ProjectSpaceVersionSource.Manual;
        if (requestedVersion.HasValue != requiresVersionNumber)
            throw new InvalidOperationException("Supply projectSpaceVersion only together with Manual version selection.");

        return source;
    }

    public static void RequireSuccess(FlowBloxWebApiService.ApiResponse response)
    {
        if (response.Success)
            return;

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new InvalidOperationException(LoginHint);

        throw new InvalidOperationException(response.ErrorMessage ?? "Project Space request failed.");
    }
}

using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;

namespace FlowBlox.Core.Util.Projects;

public static class ProjectSpaceVersionResolver
{
    public static FbProjectVersionResult LatestStable(FbProjectResult project) => project.Versions?
        .Where(version => version.VersionNumber > 0 && version.HasContent != false)
        .MaxBy(version => version.VersionNumber);

    public static async Task<int?> ResolveLatestAsync(
        string projectGuid,
        string token,
        FlowBloxWebApiService api)
    {
        var response = await api.GetProjectAsync(new() { Guid = projectGuid }, token).ConfigureAwait(false);
        if (response?.Success == true && response.ResultObject != null)
            return LatestStable(response.ResultObject)?.VersionNumber;

        ProjectSpaceContentCache.RequireSuccess(response, token, $"Project Space GUID={projectGuid}");
        throw new InvalidOperationException($"Project '{projectGuid}' could not be found in Project Space.");
    }
}

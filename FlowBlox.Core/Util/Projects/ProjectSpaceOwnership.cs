using FlowBlox.Core.ExternalServices.FlowBloxWebApi;

namespace FlowBlox.Core.Util.Projects;

public static class ProjectSpaceOwnership
{
    public static async Task<HashSet<Guid>> ReadAsync(string endpoint, string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            return [];

        var api = new FlowBloxWebApiService(endpoint);
        var response = await api.GetProjectsAsync(token, mine: true);
        if (!response.Success || response.ResultObject == null)
            return [];

        return response.ResultObject
            .Select(project => Guid.TryParse(project.Guid, out var guid) ? guid : Guid.Empty)
            .Where(guid => guid != Guid.Empty)
            .ToHashSet();
    }
}

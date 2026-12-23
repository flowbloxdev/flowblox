using static FlowBlox.Core.ExternalServices.FlowBloxWebApi.FlowBloxWebApiService;

namespace FlowBlox.Core.Util.Projects;

internal sealed class ProjectSpaceUploadResult(ApiResponse? response, string? projectSpaceGuid)
{
    public ApiResponse? Response { get; } = response;
    public string? ProjectSpaceGuid { get; } = projectSpaceGuid;
}

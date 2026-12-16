using FlowBlox.Core.ExternalServices.FlowBloxWebApi;

namespace FlowBlox.Core.Util.Projects;

public sealed class ProjectSpaceRequestException : InvalidOperationException
{
    public ProjectSpaceRequestException(FlowBloxWebApiService.ApiResponse response)
        : base(response?.ErrorMessage ?? "Project Space request failed.")
    {
        ErrorCode = response?.ErrorCode;
        Revision = response?.Revision;
        UpdatedAt = response?.UpdatedAt;
    }

    public string ErrorCode { get; }
    public long? Revision { get; }
    public DateTime? UpdatedAt { get; }
}

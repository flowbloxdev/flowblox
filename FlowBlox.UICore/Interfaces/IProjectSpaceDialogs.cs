using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;

namespace FlowBlox.UICore.Shared.Interfaces;

public interface IProjectSpaceDialogs
{
    Task<FlowBlox.UICore.ViewModels.PSProjects.PSProjectSelection> SelectProjectAsync();
    Task<int?> CreateVersionAsync(FlowBloxWebApiService service, string token, FbProjectResult project);
    Task<bool> EditMetadataAsync(FlowBloxWebApiService service, string token, FbProjectResult project);
    Task<bool> EditVersionMetadataAsync(FlowBloxWebApiService service, string token, FbProjectResult project, FbProjectVersionResult version);
}

using System.Threading.Tasks;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Shared.Interfaces;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class NativeProjectSpaceDialogs(IOwnerService owners) : IProjectSpaceDialogs
{
    public async Task<FlowBlox.UICore.ViewModels.PSProjects.PSProjectSelection> SelectProjectAsync()
    {
        var dialog = new PSProjectsWindow();
        return await NativeDialogHost.ShowAsync(dialog, owners) ? dialog.Selection : null;
    }

    public async Task<int?> CreateVersionAsync(FlowBloxWebApiService service, string token, FbProjectResult project)
    {
        var dialog = new CreateProjectVersionWindow(service, token, project);
        return await NativeDialogHost.ShowAsync(dialog, owners) ? dialog.Tag as int? : null;
    }

    public Task<bool> EditMetadataAsync(FlowBloxWebApiService service, string token, FbProjectResult project) =>
        NativeDialogHost.ShowAsync(new EditProjectMetadataWindow(service, token, project), owners);

    public Task<bool> EditVersionMetadataAsync(FlowBloxWebApiService service, string token, FbProjectResult project, FbProjectVersionResult version) =>
        NativeDialogHost.ShowAsync(new EditProjectVersionMetadataWindow(service, token, project, version), owners);
}

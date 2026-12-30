using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.Shared.Interfaces;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeProjectMetadataAsync(Action<bool, string> check, string directory)
    {
        await using var server = new AccountApiServer(string.Empty);
        var api = new FlowBloxWebApiService(server.Endpoint);
        var service = FlowBloxServiceLocator.Instance.GetService<IProjectSpaceDialogs>();
        var project = new FbProjectResult { Guid = "synthetic-project", Name = "Original", Description = "Original description" };
        var cancellation = service.EditMetadataAsync(api, "synthetic-token", project);
        var metadata = await WaitNativeOwnedAsync<Native.EditProjectMetadataWindow>(_window);
        metadata.FindControl<TextBox>("ProjectNameInput").Text = "Discarded";
        InvokeOptionsButton(metadata.FindControl<Button>("BackButton"));
        check(!await cancellation && project.Name == "Original" && !server.Requests.ContainsKey("PUT project.php"),
            "Native Project Space metadata Back leaves the original project and backend unchanged");
        var save = service.EditMetadataAsync(api, "synthetic-token", project);
        metadata = await WaitNativeOwnedAsync<Native.EditProjectMetadataWindow>(_window);
        metadata.FindControl<TextBox>("ProjectNameInput").Text = "Updated";
        metadata.FindControl<TextBox>("ProjectDescriptionInput").Text = "Updated description";
        metadata.FindControl<ComboBox>("VisibilityInput").SelectedItem = FbProjectVisibility.Public;
        await Task.Delay(25);
        SaveNativeOptionsImage(metadata, Path.Combine(directory, "native-project-metadata.png"));
        InvokeOptionsButton(metadata.FindControl<Button>("SaveButton"));
        check(await save.WaitAsync(TimeSpan.FromSeconds(5)) && project.Name == "Updated" &&
              project.Visibility == FbProjectVisibility.Public && server.Requests.ContainsKey("PUT project.php"),
            "Native Project Space metadata Save applies its draft through the existing API and updates the selected project");

        var create = service.CreateVersionAsync(api, "synthetic-token", project);
        var createWindow = await WaitNativeOwnedAsync<Native.CreateProjectVersionWindow>(_window);
        createWindow.FindControl<TextBox>("CommentInput").Text = "Synthetic version comment";
        await Task.Delay(25);
        InvokeOptionsButton(createWindow.FindControl<Button>("CreateButton"));
        check(await create.WaitAsync(TimeSpan.FromSeconds(5)) == 7 &&
              server.Requests["POST project_version.php"].Value<string>("Comment") == "Synthetic version comment",
            "Native Project Space version creation returns the backend version number with the entered comment");

        var version = new FbProjectVersionResult { VersionNumber = 7, Comment = "Original comment" };
        var edit = service.EditVersionMetadataAsync(api, "synthetic-token", project, version);
        var versionWindow = await WaitNativeOwnedAsync<Native.EditProjectVersionMetadataWindow>(_window);
        versionWindow.FindControl<TextBox>("CommentInput").Text = "Updated comment";
        await Task.Delay(25);
        InvokeOptionsButton(versionWindow.FindControl<Button>("SaveButton"));
        check(await edit.WaitAsync(TimeSpan.FromSeconds(5)) && version.Comment == "Updated comment" &&
              server.Requests["PUT project_version.php"].Value<int>("Version") == 7,
            "Native version metadata updates the selected version comment without creating a different version");
    }
}

using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using Newtonsoft.Json.Linq;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeProjectPublishAsync(Action<bool, string> check, string directory)
    {
        await using var server = new AccountApiServer(string.Empty);
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl);
        var previousEndpoint = option.PersistentValue;
        option.PersistentValue = server.Endpoint;
        FlowBloxAccountManager.Instance.SetSession(server.Endpoint, new FbUserData { UserName = "synthetic" }, "synthetic-token");
        var project = new FlowBloxProject { ProjectName = "SyntheticPublish", ProjectDescription = "Synthetic description" };
        var prepared = 0;
        var restored = 0;
        try
        {
            var window = new Native.CreateOrUpdatePSProjectWindow(project, _ => prepared++, _ => restored++);
            var completion = window.ShowDialog<bool>(_window);
            try
            {
                await WaitNativePropertyAsync(() => window.ViewModel.CanSave);
                window.UpdateLayout();
                var form = window.GetVisualDescendants().OfType<Native.ProjectSpaceProjectFormControl>().Single();
                form.FindControl<TextBox>("ProjectNameInput").Text = "Synthetic published title";
                await Task.Delay(25);
                InvokeOptionsButton(window.FindControl<Button>("SaveButton"));
                var message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
                check(window.ViewModel.IsBusy && string.IsNullOrEmpty(window.ViewModel.ErrorText) && !window.FindControl<Button>("BackButton").IsEffectivelyEnabled,
                    "Native project publication awaits its success message while keeping closing and repeated Save unavailable");
                ClickOptionsButton(message, "AcceptButton");
                check(await completion.WaitAsync(TimeSpan.FromSeconds(5)) && prepared == 1 && restored == 1 &&
                      project.ProjectSpaceGuid == "00000000-0000-0000-0000-000000000123" && project.ProjectSpaceEndpointUri == server.Endpoint,
                    "Native project Create publishes through the original prepare/upload/restore pipeline and links the returned Project Space identity");
                var content = server.Requests["PUT project.php"].Value<string>("ContentBase64");
                using var buffer = new MemoryStream(Convert.FromBase64String(content));
                using var archive = new ZipArchive(buffer, ZipArchiveMode.Read);
                var entry = archive.GetEntry("project_file.json");
                using var reader = new StreamReader(entry.Open());
                var uploaded = JObject.Parse(await reader.ReadToEndAsync());
                check(uploaded.Value<string>("ProjectName") == "SyntheticPublish",
                    "Native publication uploads a readable project package while retaining the local project name independently of its catalog title");
            }
            finally
            {
                if (window.IsVisible)
                    window.Close(false);
            }

            var identity = project.ProjectGuid;
            window = new Native.CreateOrUpdatePSProjectWindow(project, _ => prepared++, _ => restored++);
            completion = window.ShowDialog<bool>(_window);
            try
            {
                await WaitNativePropertyAsync(() => window.ViewModel.ProjectName == "Synthetic remote project");
                window.UpdateLayout();
                var form = window.GetVisualDescendants().OfType<Native.ProjectSpaceProjectFormControl>().Single();
                var description = form.FindControl<TextBox>("ProjectDescriptionInput");
                check(window.ViewModel.SelectedTabIndex == 1 && description.IsReadOnly,
                    "Reopening native publication selects Update and keeps the description read-only while it uses the local project description");
                form.FindControl<CheckBox>("UseDescriptionToggle").IsChecked = false;
                description.Text = "Separate catalog description";
                form.FindControl<TextBox>("ProjectNameInput").Text = "Updated catalog title";
                await Task.Delay(25);
                SaveNativeOptionsImage(window, Path.Combine(directory, "native-project-publish.png"));
                InvokeOptionsButton(window.FindControl<Button>("SaveButton"));
                var message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(window);
                ClickOptionsButton(message, "AcceptButton");
                var saved = await completion.WaitAsync(TimeSpan.FromSeconds(5));
                var metadata = server.History.Last(request => request.Route == "PUT project.php" && request.Body["Name"]?.Type == JTokenType.String).Body;
                check(saved && project.ProjectGuid == identity && prepared == 2 && restored == 2 &&
                      metadata.Value<string>("Name") == "Updated catalog title" && metadata.Value<string>("Description") == "Separate catalog description" &&
                      server.History.Count(request => request.Route == "POST project.php") == 1,
                    "Native Update saves separate catalog metadata and fresh content while preserving the original project identity and creating no second remote project");
            }
            finally
            {
                if (window.IsVisible)
                    window.Close(false);
            }
        }
        finally
        {
            FlowBloxAccountManager.Instance.SetSession(server.Endpoint, null, null);
            option.PersistentValue = previousEndpoint;
        }
    }
}

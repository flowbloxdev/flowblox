using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.SubFlows;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.Views;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckSubFlowCheckInAsync(Action<bool, string> check, string directory)
    {
        foreach (var mode in new[] { "publish", "save-caller-locally", "skip-active-caller", "skip-detached-caller", "publish-only", "invalid-child", "recover-link" })
        {
            var recoverLink = mode == "recover-link";
            var scenario = Path.Combine(directory, "check-in-" + mode);
            Directory.CreateDirectory(scenario);
            var child = SaveCheckInFixture(scenario, "Child");
            var skipped = SaveCheckInFixture(scenario, "Skipped");
            var parent = SaveCheckInFixture(scenario, "Parent", child, skipped);
            parent.FlowBloxRegistry.RegisterFlowBlock(new ExecuteProjectFlowBlock
            {
                Name = "RemoteOnly", ProjectSpaceGuid = Guid.NewGuid().ToString("N")
            });
            parent.Save(parent.ProjectFilePath);
            var root = mode == "skip-detached-caller" || recoverLink ? SaveCheckInFixture(scenario, "Root", parent) : parent;
            if (mode == "skip-detached-caller")
            {
                root.FlowBloxRegistry.RegisterFlowBlock(new ExecuteProjectFlowBlock
                {
                    Name = "Child",
                    ProjectFile = skipped.ProjectFilePath
                });
                root.Save(root.ProjectFilePath);
            }
            var childGuid = Guid.NewGuid().ToString("N");
            var parentGuid = Guid.NewGuid().ToString("N");
            var skippedGuid = mode == "publish" ? Guid.NewGuid().ToString("N") : null;
            var requests = new ConcurrentQueue<string>();
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            using var stop = new System.Threading.CancellationTokenSource();
            var endpoint = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
            var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl);
            var previousEndpoint = option.Value;
            var accounts = FlowBloxAccountManager.Instance;
            if (skippedGuid != null)
            {
                skipped.ProjectSpaceGuid = skippedGuid;
                skipped.ProjectSpaceEndpointUri = endpoint;
                skipped.State.AcknowledgePublication(skipped.State.CapturePublishedFingerprint(), 1, null);
                skipped.Save(skipped.ProjectFilePath);
            }
            if (recoverLink)
            {
                // A previous attempt saved the child binding, but stopped before rewriting the caller.
                child.ProjectSpaceGuid = childGuid;
                child.ProjectSpaceEndpointUri = endpoint;
                child.State.AcknowledgePublication(child.State.CapturePublishedFingerprint(), 1, null);
                child.Save(child.ProjectFilePath);
            }
            option.Value = endpoint;
            accounts.SetSession(endpoint, new FbUserData { UserName = "check-in-test" }, "synthetic-token");
            var serve = RespondWithProjectOwnershipAsync(listener, parentGuid, true, stop.Token, (request, body) =>
            {
                if (request.Contains("projects.php?mine=1", StringComparison.Ordinal))
                    return (200, JsonConvert.SerializeObject(new[] { new FbProjectResult { Guid = recoverLink ? childGuid : skippedGuid, Revision = 1 } }));

                var publishes = request.StartsWith("POST ", StringComparison.Ordinal) ||
                    request.StartsWith("PUT ", StringComparison.Ordinal);
                if (!publishes)
                    return (200, JsonConvert.SerializeObject(new FbProjectResult { Guid = parentGuid, Revision = 1 }));

                var name = JObject.Parse(body).Value<string>("Name");
                requests.Enqueue(name);
                var guid = name == "Child" ? childGuid : parentGuid;
                return (201, JsonConvert.SerializeObject(new { ProjectGuid = guid, Revision = 1 }));
            });

            Exception failure = null;
            using var observer = mode == "skip-active-caller" ? new ProjectContentObserver(root, () => true) : null;
            var window = new SubFlowCheckInView(root, _ => { }, _ => { });
            window.ContentRendered += async (_, _) =>
            {
                try
                {
                    var apply = (Button)window.FindName("CheckInButton");
                    var close = (Button)window.FindName("CloseButton");
                    var rows = (ListView)window.FindName("Rows");
                    var deadline = DateTime.UtcNow.AddSeconds(20);
                    while (!apply.IsEnabled && DateTime.UtcNow < deadline)
                        await Task.Delay(25);
                    var choices = rows.ItemsSource.Cast<SubFlowCheckInRow>().ToArray();
                    var remoteRow = choices.Single(row => row.Name == "RemoteOnly");
                    check(apply.IsEnabled && choices.Last().Name == root.ProjectName && remoteRow.IsRemoteOnly && !remoteRow.CanEdit,
                        "Check-in displays Project Space-only references with a read-only status");
                    var skippedRow = choices.Single(row => row.Name == "Skipped");
                    if (skippedGuid != null)
                        check(skippedRow.IsAlreadySaved && skippedRow.Selected.ToString() == "Skip" &&
                            skippedRow.Choices.All(choice => choice.Value.ToString() is "Skip" or "LinkExisting"),
                            "A synchronized dependency can be linked explicitly and is excluded from publication");
                    else
                        skippedRow.Selected = skippedRow.Choices[0].Value;
                    var childRow = choices.Single(row => row.Name == "Child");
                    if (recoverLink)
                    {
                        check(childRow.IsAlreadySaved && childRow.Selected.ToString() == "Skip",
                            "An already published child with a pending link is skipped until linking is selected");
                        childRow.Selected = childRow.Choices.Single(choice => choice.Value.ToString() == "LinkExisting").Value;
                    }
                    else
                    {
                        check(childRow.Selected.ToString() == "SaveAndLink", "A new local dependency defaults to publishing and linking");
                    }
                    if (mode == "invalid-child")
                        childRow.Description = string.Empty;
                    if (mode == "publish-only")
                        childRow.Selected = childRow.Choices.Single(choice => choice.Value.ToString() == "Save").Value;
                    if (mode == "save-caller-locally")
                    {
                        var parentRow = choices.Single(row => row.Name == "Parent");
                        parentRow.Selected = parentRow.Choices.Single(choice => choice.Value.ToString() == "SaveLocal").Value;
                    }
                    if (recoverLink || mode is "skip-active-caller" or "skip-detached-caller" or "publish-only")
                    {
                        foreach (var callerRow in choices.Where(row => row.Name is "Parent" or "Root"))
                            callerRow.Selected = callerRow.Choices[0].Value;
                    }
                    apply.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    deadline = DateTime.UtcNow.AddSeconds(20);
                    while (!close.IsEnabled && DateTime.UtcNow < deadline)
                        await Task.Delay(25);
                    if (!close.IsEnabled)
                        listener.Stop();
                    string[] expected = mode switch
                    {
                        "publish" => ["Child", "Parent"],
                        "invalid-child" or "recover-link" => [],
                        _ => ["Child"]
                    };
                    check(close.IsEnabled && requests.SequenceEqual(expected),
                        "Check-in stops on failure and publishes the selected dependency before its caller on success");
                    var savedParent = FlowBloxProject.FromFile(parent.ProjectFilePath);
                    var savedCall = savedParent.FlowBlocks.OfType<ExecuteProjectFlowBlock>().Single(block => block.Name == "Child");
                    var childBinding = FlowBloxProject.FromFile(child.ProjectFilePath).ProjectSpaceGuid;
                    var skippedBinding = FlowBloxProject.FromFile(skipped.ProjectFilePath).ProjectSpaceGuid;
                    check(File.Exists(child.ProjectFilePath) && (skippedGuid == null ? string.IsNullOrWhiteSpace(skippedBinding) : skippedBinding == skippedGuid),
                        "Local working copies remain available and an excluded child keeps its binding");
                    check(mode == "invalid-child" ? string.IsNullOrWhiteSpace(childBinding) : childBinding == childGuid,
                        "A successful upload persists the Project Space binding in the local child");
                    check(mode is "invalid-child" or "skip-active-caller" or "publish-only"
                        ? savedCall.ProjectFile == child.ProjectFilePath && string.IsNullOrWhiteSpace(savedCall.ProjectSpaceGuid)
                        : savedCall.ProjectSpaceGuid == childGuid && string.IsNullOrWhiteSpace(savedCall.ProjectFile)
                            && savedCall.VersionSource == ProjectSpaceVersionSource.LatestStableOrWorking,
                        "A detached caller is linked on disk; an active skipped caller and a publish-only child leave the caller file untouched");
                    if (recoverLink)
                        check(requests.IsEmpty && savedCall.ProjectSpaceGuid == childGuid && window.HasSavedChanges,
                            "Reopening after an interrupted link reuses the saved child binding without publishing again");
                    if (mode == "skip-active-caller")
                    {
                        deadline = DateTime.UtcNow.AddSeconds(5);
                        while (parent.State.LocalSaveState != ProjectSaveState.Unsaved && DateTime.UtcNow < deadline)
                            await Task.Delay(25);

                        var activeCall = parent.FlowBloxRegistry.GetFlowBlocks<ExecuteProjectFlowBlock>().Single(block => block.Name == "Child");
                        check(activeCall.ProjectSpaceGuid == childGuid && parent.State.LocalSaveState == ProjectSaveState.Unsaved,
                            "Linking updates the active caller in memory and marks the edit as unsaved");
                    }
                    if (mode == "skip-detached-caller")
                    {
                        var unrelatedCall = root.FlowBloxRegistry.GetFlowBlocks<ExecuteProjectFlowBlock>().Single(block => block.Name == "Child");
                        check(unrelatedCall.ProjectFile == skipped.ProjectFilePath && string.IsNullOrWhiteSpace(unrelatedCall.ProjectSpaceGuid),
                            "Linking a detached caller leaves the same-named block in the active project untouched");
                    }
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    window.Close();
                }
            };
            try
            {
                WpfDialogHost.ShowDialog(window, _window);
                if (failure != null)
                    throw failure;
            }
            finally
            {
                stop.Cancel();
                accounts.SetSession(endpoint, null, null);
                option.Value = previousEndpoint;
                try
                {
                    await serve.WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested)
                {
                }
            }
        }
    }

    private static FlowBloxProject SaveCheckInFixture(string directory, string name, params FlowBloxProject[] children)
    {
        var project = new FlowBloxProject { ProjectName = name, ProjectDescription = $"{name} description" };
        foreach (var child in children)
            project.FlowBloxRegistry.RegisterFlowBlock(new ExecuteProjectFlowBlock { Name = child.ProjectName, ProjectFile = child.ProjectFilePath });
        project.Save(Path.Combine(directory, name + ".fbprj"));
        return project;
    }

    private async Task CheckProjectSpaceSaveAsDetachesLocalFileAsync(Action<bool, string> check, string directory)
    {
        var project = new FlowBloxProject
        {
            ProjectName = "Save As source",
            ProjectSpaceGuid = Guid.NewGuid().ToString(),
            ProjectSpaceVersion = 7
        };
        var originalFile = Path.GetFullPath(Path.Combine(directory, "save-as-source.fbprj"));
        project.Save(originalFile);
        var originalContent = File.ReadAllBytes(originalFile);
        var originalSidecar = File.ReadAllBytes(Path.ChangeExtension(originalFile, ".fblocaldata"));
        check(await _window.RestoreProjectStateWithoutConfirmationAsync(project), "Save As source opens in the desktop host");
        _window.SetProjectFile(originalFile);

        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        using var stop = new System.Threading.CancellationTokenSource();
        var endpoint = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
        var newGuid = Guid.NewGuid().ToString();
        var serve = RespondWithProjectOwnershipAsync(listener, newGuid, true, stop.Token);
        try
        {
            var response = await project.SaveToProjectSpaceAsync(
                newGuid, "synthetic-token", new FlowBloxWebApiService(endpoint), generateNewProjectGuid: true,
                publication: new FbProjectChangeRequest { ExpectedRevision = 1 });
            check(response.Success, $"PS Save As completes against the synthetic server ({response.ErrorMessage})");
            var pathField = _window.GetType().GetField("_recentProjectPath",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            var guidField = _window.GetType().GetField("_recentProjectSpaceGuid",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            check(string.IsNullOrEmpty(project.ProjectFilePath)
                    && string.IsNullOrEmpty(FlowBloxProjectManager.Instance.ActiveProjectPath)
                    && string.IsNullOrEmpty((string)pathField.GetValue(_window))
                    && Equals(guidField.GetValue(_window), newGuid),
                "PS Save As clears every active local path and retains the new PS GUID for reload");
            check(originalContent.SequenceEqual(File.ReadAllBytes(originalFile))
                    && originalSidecar.SequenceEqual(File.ReadAllBytes(Path.ChangeExtension(originalFile, ".fblocaldata"))),
                "PS Save As leaves the original local project and its PS metadata unchanged");
        }
        finally
        {
            stop.Cancel();
            try
            {
                await serve.WaitAsync(TimeSpan.FromSeconds(5));
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
            }
        }
    }

    private async Task CheckProjectSpaceSaveModesAsync(Action<bool, string> check)
    {
        foreach (var scenario in new[]
        {
            (OwnProject: true, Version: (int?)null),
            (OwnProject: false, Version: (int?)null),
            (OwnProject: true, Version: (int?)7)
        })
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var endpoint = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
            var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl);
            var previousEndpoint = option.Value;
            var accounts = FlowBloxAccountManager.Instance;
            try
            {
                option.Value = endpoint;
                accounts.SetSession(endpoint, new FbUserData { UserName = "save-check" }, "save-check-token");
                using var stop = new System.Threading.CancellationTokenSource();
                var project = new FlowBloxProject
                {
                    ProjectName = "Local edited name",
                    ProjectDescription = "Local edited description",
                    ProjectSpaceGuid = Guid.NewGuid().ToString(),
                    ProjectSpaceVersion = scenario.Version,
                    ProjectSpaceEndpointUri = endpoint
                };
                var serve = scenario.Version.HasValue
                    ? Task.CompletedTask
                    : RespondWithProjectOwnershipAsync(listener, project.ProjectSpaceGuid, scenario.OwnProject, stop.Token);
                var dialog = new CreateOrUpdatePSProjectWindow(project);
                var model = (CreateOrUpdatePSProjectViewModel)dialog.DataContext;
                Exception failure = null;
                dialog.ContentRendered += async (_, _) =>
                {
                    try
                    {
                        var deadline = DateTime.UtcNow.AddSeconds(5);
                        while ((model.IsBusy || model.IsInitializing) && DateTime.UtcNow < deadline)
                            await Task.Delay(25);

                        var allowUpdate = scenario.OwnProject && !scenario.Version.HasValue;
                        dialog.UpdateLayout();
                        check(model.ShowUpdateTab == allowUpdate && model.CanSelectUpdateTab == allowUpdate
                                && model.SelectedTabIndex == (allowUpdate ? 1 : 0),
                            $"Only an owned working project offers and selects Update (own={scenario.OwnProject}, version={scenario.Version}, shown={model.ShowUpdateTab}, enabled={model.CanSelectUpdateTab}, tab={model.SelectedTabIndex}, busy={model.IsBusy})");
                        check(model.CanSave && string.IsNullOrEmpty(model.ErrorText),
                            $"Save mode is ready without an API error (busy={model.IsBusy}, server={serve.Status}, guid={model.ProjectGuid}, name={model.ProjectName}, error={model.ErrorText}, context={System.Threading.SynchronizationContext.Current?.GetType().Name})");
                        if (!allowUpdate)
                        {
                            check(string.IsNullOrEmpty(model.ProjectGuid) && model.ProjectName == project.ProjectName,
                                "Save As starts without a target PS GUID and preserves local edits");
                            model.SelectedTabIndex = 1;
                            check(model.SelectedTabIndex == 0 && string.IsNullOrEmpty(model.ProjectGuid),
                                "Unavailable Update cannot be reselected for a foreign or stable project");
                        }
                        check(project.ProjectSpaceVersion == scenario.Version && !string.IsNullOrEmpty(project.ProjectSpaceGuid),
                            "Opening the save dialog preserves the source project identity until saving");
                    }
                    catch (Exception exception)
                    {
                        failure = exception;
                    }
                    finally
                    {
                        dialog.Close();
                    }
                };
                WpfDialogHost.ShowDialog(dialog, _window);
                stop.Cancel();
                try
                {
                    await serve.WaitAsync(TimeSpan.FromSeconds(5));
                }
                catch (OperationCanceledException) when (stop.IsCancellationRequested)
                {
                }
                if (failure != null)
                    throw failure;
            }
            finally
            {
                accounts.SetSession(endpoint, null, null);
                option.Value = previousEndpoint;
            }
        }
    }

    private static async Task RespondWithProjectOwnershipAsync(
        TcpListener listener,
        string guid,
        bool ownProject,
        System.Threading.CancellationToken cancellationToken,
        Func<string, string, (int Status, string Body)> respond = null)
    {
        var metadata = new FbProjectResult { Revision = 1, Guid = guid, Name = "Remote name", Description = "Remote description" };
        while (!cancellationToken.IsCancellationRequested)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
            var request = await reader.ReadLineAsync().ConfigureAwait(false);
            var contentLength = 0;
            string header;
            while (!string.IsNullOrEmpty(header = await reader.ReadLineAsync().ConfigureAwait(false)))
            {
                if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                    contentLength = int.Parse(header["Content-Length:".Length..].Trim());
            }
            var content = new char[contentLength];
            if (contentLength > 0)
                await reader.ReadBlockAsync(content, 0, content.Length).ConfigureAwait(false);
            var isOwnList = request.Contains("projects.php?mine=1", StringComparison.Ordinal);
            var result = respond?.Invoke(request, new string(content)) ?? (200, isOwnList
                ? JsonConvert.SerializeObject(ownProject ? new[] { metadata } : Array.Empty<FbProjectResult>())
                : JsonConvert.SerializeObject(metadata));
            var body = Encoding.UTF8.GetBytes(result.Item2);
            var headers = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 {result.Item1} Result\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
            await stream.WriteAsync(headers).ConfigureAwait(false);
            await stream.WriteAsync(body).ConfigureAwait(false);
        }
    }

    private async Task CheckMissingProjectSpaceGuidAsync(Action<bool, string> check)
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl);
        var previousEndpoint = option.Value;
        var accounts = FlowBloxAccountManager.Instance;
        try
        {
            option.Value = endpoint;
            accounts.SetSession(endpoint, new FbUserData { UserName = "save-check" }, "save-check-token");
            var project = new FlowBloxProject
            {
                ProjectName = "Local project",
                ProjectDescription = "Local description",
                ProjectSpaceGuid = Guid.NewGuid().ToString(),
                ProjectSpaceEndpointUri = endpoint
            };
            var serve = RespondWithMissingProjectAsync(listener);
            var dialog = new CreateOrUpdatePSProjectWindow(project);
            var model = (CreateOrUpdatePSProjectViewModel)dialog.DataContext;
            Exception failure = null;
            dialog.ContentRendered += async (_, _) =>
            {
                try
                {
                    var deadline = DateTime.UtcNow.AddSeconds(5);
                    while (string.IsNullOrWhiteSpace(model.MissingProjectHint) && DateTime.UtcNow < deadline)
                        await Task.Delay(25);

                    check(model.MissingProjectHint?.Contains(project.ProjectSpaceGuid, StringComparison.Ordinal) == true,
                        "A missing Project Space GUID shows a specific recovery hint with its GUID");
                    dialog.UpdateLayout();
                    var hint = (TextBlock)dialog.FindName("MissingProjectHintText");
                    check(hint.Text == model.MissingProjectHint && !model.CanSave && string.IsNullOrEmpty(model.ErrorText),
                        "The save dialog displays the recovery hint and blocks updating the missing project without a generic error popup");
                    check(model.ProjectName == project.ProjectName && model.ProjectDescription == project.ProjectDescription,
                        "Missing remote projects retain the local name and description");
                    model.SelectedTabIndex = 0;
                    check(string.IsNullOrEmpty(model.MissingProjectHint) && string.IsNullOrEmpty(model.ProjectGuid) && model.CanSave,
                        "Switching to Create new project clears the missing-GUID hint and allows creation with a new server GUID");
                }
                catch (Exception exception)
                {
                    failure = exception;
                }
                finally
                {
                    dialog.Close();
                }
            };
            WpfDialogHost.ShowDialog(dialog, _window);
            await serve.WaitAsync(TimeSpan.FromSeconds(5));
            if (failure != null)
                throw failure;
        }
        finally
        {
            accounts.SetSession(endpoint, null, null);
            option.Value = previousEndpoint;
        }
    }

    private static async Task RespondWithMissingProjectAsync(TcpListener listener)
    {
        using var client = await listener.AcceptTcpClientAsync().ConfigureAwait(false);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
        while (!string.IsNullOrEmpty(await reader.ReadLineAsync().ConfigureAwait(false)))
        {
        }

        var body = Encoding.UTF8.GetBytes("{\"error\":\"Project not found\",\"errorCode\":\"PROJECT_NOT_FOUND\"}");
        var headers = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 404 Not Found\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(headers).ConfigureAwait(false);
        await stream.WriteAsync(body).ConfigureAwait(false);
    }
}

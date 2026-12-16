using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Controls;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;
using Newtonsoft.Json;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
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
        System.Threading.CancellationToken cancellationToken)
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
            var body = Encoding.UTF8.GetBytes(isOwnList
                ? JsonConvert.SerializeObject(ownProject ? new[] { metadata } : Array.Empty<FbProjectResult>())
                : JsonConvert.SerializeObject(metadata));
            var headers = Encoding.ASCII.GetBytes(
                $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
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

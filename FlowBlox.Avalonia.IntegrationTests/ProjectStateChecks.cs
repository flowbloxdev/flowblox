using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Dialogs;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckRevisionChooserAsync(string directory, List<string> results)
    {
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var endpoint = $"http://127.0.0.1:{((System.Net.IPEndPoint)listener.LocalEndpoint).Port}/";
        using var stop = new System.Threading.CancellationTokenSource();
        var serve = RespondWithChooserRevisionAsync(listener, stop.Token);
        var option = FlowBlox.Core.Util.FlowBloxOptions.GetOptionInstance().GetOption(FlowBlox.Core.Constants.OptionsConstants.PathsProjectDir);
        var previousDirectory = option.PersistentValue;
        MessageBoxWindow chooser = null;
        try
        {
            var candidateDirectory = Path.Combine(directory, "chooser-candidate");
            Directory.CreateDirectory(candidateDirectory);
            option.PersistentValue = candidateDirectory;
            var candidate = new FlowBloxProject
            {
                ProjectName = "Chooser revision fixture",
                ProjectDescription = "Base",
                ProjectSpaceGuid = Guid.NewGuid().ToString(),
                ProjectSpaceEndpointUri = endpoint
            };
            candidate.RefreshOrderedTopLevelCollectionsForSerialization();
            candidate.State.AcknowledgePublication(candidate.State.CapturePublishedFingerprint(), 7, null);
            candidate.ProjectDescription = "Unpublished local changes";
            candidate.Save(Path.Combine(candidateDirectory, "candidate.fbprj"));
            var current = FlowBloxProjectManager.Instance.ActiveProject;
            var pending = _window.ProjectOpenSelection.ResolveAsync(new FlowBlox.Core.Models.Project.Launcher.ProjectShortcut
            {
                Name = candidate.ProjectName,
                ProjectSpaceGuid = candidate.ProjectSpaceGuid,
                ApiEndpoint = endpoint
            });
            chooser = await WaitForProjectOpeningDialogAsync();
            Require(chooser.GetVisualDescendants().OfType<SelectableTextBlock>().Any(text =>
                    text.Foreground is ISolidColorBrush brush && brush.Color == Color.Parse(ProjectStatePresentation.ConflictColor)),
                "The actual source chooser derives Conflict from persisted local checkpoints and a newer server revision", results);
            Require(ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject),
                "The project remains loaded throughout revision lookup and source selection", results);
            chooser.Activate();
            await Task.Delay(150);
            using (var picture = CaptureDesktopWindow())
                picture.Save(Path.Combine(directory, "project-state-chooser.png"));
            chooser.FindControl<WrapPanel>("Actions").Children.OfType<Button>().Single(button => Equals(button.Tag, "close"))
                .RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            chooser = null;
            Require(await pending == null && ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject),
                "Canceling a revision-aware source choice preserves the active project", results);
            var sidecar = Path.Combine(candidateDirectory, "candidate.fblocaldata");
            var legacyData = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(sidecar));
            legacyData.Remove("FingerprintFormat");
            legacyData.Remove("BaselineRevision");
            File.WriteAllText(sidecar, legacyData.ToString());
            pending = _window.ProjectOpenSelection.ResolveAsync(new FlowBlox.Core.Models.Project.Launcher.ProjectShortcut
            {
                Name = candidate.ProjectName,
                ProjectSpaceGuid = candidate.ProjectSpaceGuid,
                ApiEndpoint = endpoint
            });
            chooser = await WaitForProjectOpeningDialogAsync();
            await Task.Delay(200);
            Require(!chooser.GetVisualDescendants().OfType<SelectableTextBlock>().Any(text =>
                    string.Concat(text.Inlines.OfType<global::Avalonia.Controls.Documents.Run>().Select(run => run.Text))
                        .Contains(ProjectStatePresentation.RemoteText(ProjectRemoteComparisonState.Unknown))),
                "A legacy local working opens the source chooser without an Unknown status or an exception", results);
            chooser.FindControl<WrapPanel>("Actions").Children.OfType<Button>().Single(button => Equals(button.Tag, "close"))
                .RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            chooser = null;
            Require(await pending == null && ReferenceEquals(current, FlowBloxProjectManager.Instance.ActiveProject),
                "Canceling a legacy source choice preserves the current project", results);
        }
        finally
        {
            chooser?.Close();
            option.PersistentValue = previousDirectory;
            stop.Cancel();
            try
            {
                await serve;
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
            }
        }
    }

    private static async Task RespondWithChooserRevisionAsync(
        System.Net.Sockets.TcpListener listener,
        System.Threading.CancellationToken cancellationToken)
    {
        using var client = await listener.AcceptTcpClientAsync(cancellationToken);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        while (!string.IsNullOrEmpty(await reader.ReadLineAsync(cancellationToken)))
        {
        }
        var body = System.Text.Encoding.UTF8.GetBytes("{\"Revision\":8,\"UpdatedAt\":\"2026-12-01T10:00:00Z\"}");
        var header = System.Text.Encoding.ASCII.GetBytes(
            $"HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(header, cancellationToken);
        await stream.WriteAsync(body, cancellationToken);
    }

    private async Task CheckRuntimeNotificationSaveStateAsync(string directory, List<string> results)
    {
        var project = new FlowBloxProject { ProjectName = "Notification save state" };
        var registry = project.FlowBloxRegistry;
        registry.Register(registry.CreateFlowBlockUnregistered<FlowBlox.Core.Models.FlowBlocks.SequenceFlow.StartFlowBlock>());
        var block = registry.CreateFlowBlockUnregistered<FlowBlox.Core.Models.FlowBlocks.TextOperations.FormatFlowBlock>();
        block.FormatExpression = "Runtime fixture";
        block.Location = new System.Drawing.Point(100, 100);
        registry.Register(block);
        Require(await _window.RestoreProjectStateWithoutConfirmationAsync(project),
            "The notification fixture opens through the desktop lifecycle", results);
        var panel = (ProjectPanelWpfControl)ProjectPanelView.WpfContent;
        var node = panel.ViewModel.Nodes.Single(item => ReferenceEquals(item.InternalFlowBlock, block));
        var path = Path.Combine(directory, "notification-state.fbprj");
        _window.SaveActiveProjectFile(path);
        var location = block.Location;
        var center = node.Y + node.Height / 2d;
        var runtime = new FlowBlox.Core.Models.Runtime.FlowBloxRuntime(project);
        block.CreateNotification(runtime,
            FlowBlox.Core.Models.FlowBlocks.Selection.SequenceDetectionFlowBlock.SequenceDetectionNotifications.ReturnedNoMatches);
        await Task.Delay(350);
        Require(node.HasWarning && block.Location == location && !project.IsDirty
            && Math.Abs(center - node.Y - node.Height / 2d) < 0.1d,
            "Runtime warnings preserve the visible center and saved model coordinates without making the project dirty", results);
        _window.SaveActiveProjectFile(path);
        await Task.Delay(350);
        Require(!project.IsDirty && block.Location == location,
            "Saving with an active warning retains the local checkpoint and canonical coordinates", results);
        var from = new System.Drawing.Point((int)node.X, (int)node.Y);
        node.Y += 40;
        panel.ViewModel.CommitNodeMove(node, from, new System.Drawing.Point((int)node.X, (int)node.Y));
        var history = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance
            .GetService<FlowBlox.UICore.Interfaces.IFlowBloxProjectComponentProvider>().GetCurrentChangelist();
        Require(project.IsDirty && block.Location.Y == location.Y + 40,
            "Moving a warning node records a real content change", results);
        history.Undo();
        await Task.Delay(350);
        Require(block.Location == location && !project.IsDirty,
            "Undo of a warning-node move restores the canonical saved coordinates", results);
        block.ResetNotifications(runtime);
        await Task.Delay(350);
        Require(!node.HasNotification && block.Location == location && !project.IsDirty,
            "Clearing runtime notifications preserves the local saved state", results);
        foreach (var y in new[] { 0, 10 })
        {
            block.Location = new System.Drawing.Point(location.X, y);
            _window.SaveActiveProjectFile(path);
            block.CreateNotification(runtime,
                FlowBlox.Core.Models.FlowBlocks.Selection.SequenceDetectionFlowBlock.SequenceDetectionNotifications.ReturnedNoMatches);
            await Task.Delay(200);
            block.ResetNotifications(runtime);
            await Task.Delay(200);
            Require(block.Location.Y == y && !project.IsDirty,
                $"Notification display at the canvas edge Y={y} preserves saved coordinates", results);
        }
    }

    public async Task<bool> RunProjectStateAsync(string directory)
    {
        var results = new List<string>();
        string error = null;
        MessageBoxWindow dialog = null;
        try
        {
            var project = new FlowBloxProject { ProjectName = "Save state fixture", ProjectDescription = "Original" };
            Require(await _window.RestoreProjectStateWithoutConfirmationAsync(project), "The project opens in the active desktop host", results);
            var control = (ProjectPanelWpfControl)ProjectPanelView.WpfContent;
            Require(control.ViewModel.ShowNewSaveState, "A new project displays Unsaved before its first edit", results);
            project.ProjectSpaceGuid = Guid.NewGuid().ToString();
            project.ProjectSpaceEndpointUri = "https://state.flowblox.test/";
            project.State.AcknowledgePublication(project.State.CapturePublishedFingerprint(), 7, null);
            var path = Path.Combine(directory, "state-fixture.fbprj");
            project.Save(path);
            await Task.Delay(200);
            Require(control.ViewModel.ShowLocalSaveState && control.ViewModel.ShowProjectSpaceSaveState,
                "A hybrid project displays both destination groups", results);
            project.ProjectDescription = "Own changes";
            project.State.NotifyChange();
            project.State.Observe(8, null);
            await Task.Delay(200);
            Require(project.State.RemoteComparisonState == ProjectRemoteComparisonState.Conflict
                && control.ViewModel.ProjectSpaceSaveColor == ProjectStatePresentation.ConflictColor
                && _window.Title.Contains('*'), "Own edits and a newer server revision display Conflict and a dirty title marker", results);
            _window.ActivatePanel(ProjectPanelView);
            _window.Activate();
            var deadline = DateTime.UtcNow.AddSeconds(3);
            while (!IsHostedWindowVisible(ProjectPanelView.Handle) && DateTime.UtcNow < deadline)
                await Task.Delay(50);
            Require(IsHostedWindowVisible(ProjectPanelView.Handle), "The native project panel is visible before visual capture", results);
            control.UpdateLayout();
            await control.Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.Render);
            await Task.Delay(400);
            SaveMenuImage(directory, control, "project-state-panel.png");
            using (var picture = CaptureDesktopWindow())
                picture.Save(Path.Combine(directory, "project-state-conflict.png"));
            project.Save(path);
            Require(project.State.LocalSaveState == ProjectSaveState.Saved
                && project.State.ProjectSpaceSaveState == ProjectSpaceContentState.LocalChanges,
                "A local save preserves pending PS changes", results);
            project.ProjectDescription = "Original";
            project.State.NotifyChange();
            await Task.Delay(150);
            Require(project.State.RemoteComparisonState == ProjectRemoteComparisonState.RemoteChanges
                && control.ViewModel.ProjectSpaceSaveColor == ProjectStatePresentation.WarningColor,
                "Returning to PS baseline displays Remote changes in amber", results);
            var message = string.Format(ProjectStatePresentation.Text("ChoiceStatus"), "error",
                ProjectStatePresentation.RemoteText(ProjectRemoteComparisonState.Conflict));
            dialog = new MessageBoxWindow(message, "State fixture", MessageBoxButtons.Ok, MessageBoxIcon.Warning);
            dialog.Show(_window);
            await Task.Delay(150);
            var colored = dialog.GetVisualDescendants().OfType<SelectableTextBlock>()
                .Any(text => text.Text?.Contains(":::") != true
                    && text.Foreground is ISolidColorBrush brush
                    && brush.Color == Color.Parse(ProjectStatePresentation.ConflictColor));
            Require(colored, "Localized semantic text sections use the shared conflict color without literal syntax", results);
            using (var picture = CaptureDesktopWindow())
                picture.Save(Path.Combine(directory, "project-state-message.png"));
            dialog.Close();
            dialog = null;
            await CheckRevisionChooserAsync(directory, results);
            var restoredSnapshot = FlowBloxProject.FromJsonContents(
                Newtonsoft.Json.JsonConvert.SerializeObject(project, FlowBlox.Core.Util.Json.JsonSettings.ProjectExport()),
                Newtonsoft.Json.JsonConvert.SerializeObject(project.Extensions));
            restoredSnapshot.PreserveSaveStateFrom(project);
            var restore = _window.RestoreProjectStateWithoutConfirmationAsync(restoredSnapshot, preserveLatestSaveCheckpoints: true);
            project.ProjectDescription = "Saved while restoration was pending";
            project.State.AcknowledgePublication(project.State.CapturePublishedFingerprint(), 9, null);
            project.Save(path);
            Require(await restore, "Assistant snapshot restoration completes through the real desktop lifecycle", results);
            Require(restoredSnapshot.State.BaselineRevision == 9
                && restoredSnapshot.State.LocalSaveState == ProjectSaveState.Unsaved
                && restoredSnapshot.State.ProjectSpaceSaveState == ProjectSpaceContentState.LocalChanges,
                "Snapshot restoration preserves checkpoints advanced during its asynchronous opening delay", results);
            await CheckRuntimeNotificationSaveStateAsync(directory, results);
            await CheckSharedProjectOpeningAsync((passed, name) => Require(passed, name, results), directory);
        }
        catch (Exception exception)
        {
            error = exception.ToString();
        }
        finally
        {
            dialog?.Close();
            File.WriteAllText(Path.Combine(directory, "smoke-result.json"), JsonSerializer.Serialize(
                new { Passed = error == null, Checks = results, Error = error }, new JsonSerializerOptions { WriteIndented = true }));
            _window.Close();
        }
        return error == null;
    }
}

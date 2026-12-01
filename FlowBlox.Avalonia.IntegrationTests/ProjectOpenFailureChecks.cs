using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Dialogs;
using FlowBlox.Core.Logging;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckProjectOpenFailureAsync(Action<bool, string> check, string directory)
    {
        var filePath = Path.Combine(directory, "Synthetic project.fbprj");
        const string projectGuid = "synthetic-project-guid";
        const string exceptionMarker = "Serialization details must remain in the application log";
        const string innerExceptionMarker = "Synthetic inner serialization failure";
        var openTask = _window.TryOpenProjectAsync(
            () => throw new SerializationException(exceptionMarker, new InvalidDataException(innerExceptionMarker)),
            projectFilePath: filePath,
            projectSpaceGuid: projectGuid,
            projectSpaceVersion: 7);

        MessageBoxWindow dialog = null;
        for (var attempt = 0; attempt < 100 && dialog == null; attempt++)
        {
            await Task.Delay(50);
            dialog = _window.OwnedWindows.OfType<MessageBoxWindow>().SingleOrDefault();
        }

        check(dialog != null, "A project deserialization failure opens a user-facing error dialog");
        var displayedText = string.Join("\n", dialog.GetVisualDescendants().OfType<SelectableTextBlock>()
            .Select(block => string.Concat(block.Inlines.OfType<global::Avalonia.Controls.Documents.Run>().Select(run => run.Text))));
        check(!displayedText.Contains(exceptionMarker) && !displayedText.Contains(innerExceptionMarker),
            "The project-open dialog does not disclose exception details");
        dialog.FindControl<Button>("Affirmative").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        check(!await openTask.WaitAsync(TimeSpan.FromSeconds(5))
                && !_window.OwnedWindows.OfType<MessageBoxWindow>().Any(),
            "Dismissing the failure dialog completes project opening without a second technical report");

        var logPath = FlowBloxLogManager.Instance.GetLogger().GetLogfilePath();
        using var logStream = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(logStream);
        var log = await reader.ReadToEndAsync();
        check(log.Contains(exceptionMarker) && log.Contains(innerExceptionMarker)
                && log.Contains("Synthetic project") && log.Contains(projectGuid)
                && log.Contains("RequestedProjectSpaceVersion\":7") && log.Contains("FlowBloxVersion"),
            "The application log retains the full exception chain and the file, project, Project Space and application-version context");
    }
}

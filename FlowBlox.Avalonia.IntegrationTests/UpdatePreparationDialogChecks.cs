using FlowBlox.Core.Util.Updates;
using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Dialogs;
using FlowBlox.AvaloniaDesktop.Services.Updates;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Util;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckUpdatePreparationDialogsAsync(Action<bool, string> check)
    {
        var service = (UpdateShutdownScenarioService)global::FlowBlox.AvaloniaDesktop.App.StartupOptions.UpdateShutdownService;
        var confirmation = _window.ConfirmApplicationExitAsync();
        var information = await WaitForUpdateDialogAsync();
        check(GetUpdateDialogText(information).Contains("30.2.0") && !information.FindControl<Button>("Negative").IsVisible,
            "A prepared update with no other processes shows its target version before Windows Installer starts");
        ClickUpdateDialog(information, "Affirmative");
        check(await confirmation && _window.IsUpdateInstallationPending && service.StopCalls == 0,
            "Acknowledging the update information arms installation without stopping nonexistent processes");

        service.Targets.Add(new UpdateShutdownTarget { Name = "Synthetic.CLI.exe", ProcessId = 101 });
        service.Targets.Add(new UpdateShutdownTarget { Name = "Synthetic.WebServer.exe", ProcessId = 102 });
        service.Targets.Add(new UpdateShutdownTarget { Name = "Synthetic service", ServiceName = "Synthetic.Service", ProcessId = 103 });
        var declined = _window.ConfirmApplicationExitAsync();
        var question = await WaitForUpdateDialogAsync();
        var expectedList = string.Join("\n", service.Targets.Select(target => target.DisplayName));
        check(GetUpdateDialogText(question).Replace("\r\n", "\n").Contains(expectedList),
            "The shutdown confirmation lists each remaining process and Windows service on a separate line");
        ClickUpdateDialog(question, "Negative");
        check(await declined && !_window.IsUpdateInstallationPending && service.StopCalls == 0,
            "Declining process shutdown leaves all processes running and suppresses update installation");

        service.FailStop = true;
        var failed = _window.ConfirmApplicationExitAsync();
        ClickUpdateDialog(await WaitForUpdateDialogAsync(), "Affirmative");
        ClickUpdateDialog(await WaitForUpdateDialogAsync(), "Affirmative");
        check(!await failed && !_window.IsUpdateInstallationPending && service.Targets.Count == 3,
            "A failed shutdown keeps FlowBlox open and prevents installation");

        service.FailStop = false;
        var accepted = _window.ConfirmApplicationExitAsync();
        ClickUpdateDialog(await WaitForUpdateDialogAsync(), "Affirmative");
        ClickUpdateDialog(await WaitForUpdateDialogAsync(), "Affirmative");
        check(await accepted && _window.IsUpdateInstallationPending && service.Targets.Count == 0 && service.StopCalls == 2,
            "Confirmed shutdown completes before the final information dialog arms installation");
    }

    private async Task CheckExitWithoutAutomaticUpdateAsync(Action<bool, string> check)
    {
        var service = (UpdateShutdownScenarioService)global::FlowBlox.AvaloniaDesktop.App.StartupOptions.UpdateShutdownService;
        var webConfirmation = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.WebServerConfirmOnApplicationExit);
        var previousConfirmation = webConfirmation.PersistentValue;
        try
        {
            webConfirmation.PersistentValue = "false";
            var previousQueries = service.GetTargetsCalls;
            check(await _window.ConfirmApplicationExitAsync() && !_window.IsUpdateInstallationPending
                    && service.GetTargetsCalls == previousQueries,
                "Without an automatic installation the normal web-server exit path is used without update preparation");
        }
        finally
        {
            webConfirmation.PersistentValue = previousConfirmation;
        }
    }

    private async Task<MessageBoxWindow> WaitForUpdateDialogAsync()
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            await Task.Delay(30);
            var dialog = _window.OwnedWindows.OfType<MessageBoxWindow>().SingleOrDefault();
            if (dialog != null)
                return dialog;
        }
        throw new TimeoutException("The update preparation dialog did not appear.");
    }

    private static string GetUpdateDialogText(MessageBoxWindow dialog)
    {
        return string.Join("\n", dialog.GetVisualDescendants().OfType<SelectableTextBlock>()
            .Select(block => string.Concat(block.Inlines.OfType<global::Avalonia.Controls.Documents.Run>().Select(run => run.Text))));
    }

    private static void ClickUpdateDialog(MessageBoxWindow dialog, string buttonName)
    {
        dialog.FindControl<Button>(buttonName).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    }
}

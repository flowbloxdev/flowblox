using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Util;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckUpdateDownloadNotificationsAsync(Action<bool, string> check)
    {
        CheckLoadingNotificationExpiration(check);
        await CheckGenericNotificationInteractionsAsync(check);
        var service = (InstallerUpdateScenarioService)global::FlowBlox.AvaloniaDesktop.App.StartupOptions.InstallerUpdateService;
        var notifications = FlowBloxServiceLocator.Instance.GetService<IAppNotificationService>();
        var options = FlowBloxOptions.GetOptionInstance();
        var automaticDownload = options.GetOption(OptionsConstants.UpdatesAutoDownload);
        var installOnExit = options.GetOption(OptionsConstants.UpdatesInstallOnExit);
        var manifest = options.GetOption(OptionsConstants.UpdatesInstallerManifestUrl);
        var previousAutomaticDownload = automaticDownload.PersistentValue;
        var previousInstallOnExit = installOnExit.PersistentValue;
        var previousManifest = manifest.PersistentValue;
        try
        {
            automaticDownload.PersistentValue = "false";
            installOnExit.PersistentValue = "false";
            manifest.PersistentValue = "https://example.invalid/updates.xml";
            service.Prepare(new Version(30, 1, 0));
            await _window.CheckForUpdatesAsync(false);
            var available = notifications.GetCurrentNotification();
            check(available.UiActions.Single().Id == "update.download" && service.DownloadCount == 0
                    && available.Message.Contains("30.1.0"),
                "Disabling automatic downloads offers the target version without starting a download");

            await Task.Delay(50);
            var downloadButton = _window.FindControl<ItemsControl>("NotificationActions")
                .GetVisualDescendants().OfType<Button>().Single();
            downloadButton.Command.Execute(null);
            await service.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await CheckActiveDownloadNotificationAsync(check, notifications, "30.1.0", "manual");
            service.CompleteDownload("synthetic-missing-installer.msi");
            await WaitForInstallNotificationAsync(notifications);
            await CheckInstallOnExitToggleAsync(check, notifications, installOnExit);
            await CheckExitWithoutAutomaticUpdateAsync(check);
            check(!_window.FindControl<global::Avalonia.Controls.Shapes.Path>("NotificationLoader").IsVisible
                    && _window.FindControl<PathIcon>("NotificationIcon").IsVisible,
                "Completing a manual download replaces the animated loader with the notification icon");

            automaticDownload.PersistentValue = "true";
            installOnExit.PersistentValue = "true";
            service.Prepare(new Version(30, 2, 0));
            var automaticCheck = _window.CheckForUpdatesAsync(false);
            await service.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await CheckActiveDownloadNotificationAsync(check, notifications, "30.2.0", "automatic");
            service.CompleteDownload("synthetic-missing-installer.msi");
            await automaticCheck;
            check(notifications.GetCurrentNotification().UiActions.Single().Id == "update.install"
                    && notifications.GetCurrentNotification().Message.Contains("30.2.0"),
                "A completed automatic download offers installation of the target version");
            await Task.Delay(50);
            check(_window.FindControl<ItemsControl>("NotificationOptions")
                    .GetVisualDescendants().OfType<ToggleSwitch>().Single().IsChecked == true,
                "A completed automatic download restores the enabled install-on-exit preference");
            await _window.CheckForUpdatesAsync(false);
            check(service.DownloadCount == 2 && notifications.GetCurrentNotification().UiActions.Single().Id == "update.install",
                "A completed matching package is reused without another automatic download");
            await CheckUpdatePreparationDialogsAsync(check);

            service.Prepare(new Version(30, 3, 0));
            var failedCheck = _window.CheckForUpdatesAsync(false);
            await service.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            service.CompleteDownload(null);
            await failedCheck;
            check(notifications.GetCurrentNotification().UiActions.Single().Id == "update.download"
                    && notifications.GetCurrentNotification().Message.Contains("30.3.0")
                    && !_window.FindControl<global::Avalonia.Controls.Shapes.Path>("NotificationLoader").IsVisible,
                "A failed automatic download offers a manual retry for the target version");
        }
        finally
        {
            // Clear pending synthetic updates before the desktop runner closes its window.
            service.Prepare(new Version(0, 0, 0));
            await _window.CheckForUpdatesAsync(false);
            automaticDownload.PersistentValue = previousAutomaticDownload;
            installOnExit.PersistentValue = previousInstallOnExit;
            manifest.PersistentValue = previousManifest;
        }
    }

    private async Task CheckActiveDownloadNotificationAsync(Action<bool, string> check, IAppNotificationService notifications, string version, string trigger)
    {
        var notification = notifications.GetCurrentNotification();
        var loader = _window.FindControl<global::Avalonia.Controls.Shapes.Path>("NotificationLoader");
        check(notification.NotificationType == NotificationType.Loading
                && notification.UiActions.Count == 0 && notification.UiOptions.Count == 0 && notification.Message.Contains(version)
                && notification.ExpiresUtc == null
                && loader.IsVisible && !_window.FindControl<PathIcon>("NotificationIcon").IsVisible,
            "The " + trigger + " download displays its target version and keeps installation unavailable until completion");
        var previousTransform = loader.RenderTransform.Value;
        await Task.Delay(200);
        check(previousTransform != loader.RenderTransform.Value,
            "The " + trigger + " download animates the notification loader");
    }

    private static void CheckLoadingNotificationExpiration(Action<bool, string> check)
    {
        var loading = new AppNotification { NotificationType = NotificationType.Loading };
        var rejectedExpiration = false;
        try
        {
            loading.ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(1);
        }
        catch (InvalidOperationException)
        {
            rejectedExpiration = true;
        }
        check(rejectedExpiration && loading.ExpiresUtc == null,
            "Adding an expiration to a loading notification throws and preserves the valid loading state");

        var expiring = new AppNotification { ExpiresUtc = DateTimeOffset.UtcNow.AddMinutes(1) };
        var rejectedLoading = false;
        try
        {
            expiring.NotificationType = NotificationType.Loading;
        }
        catch (InvalidOperationException)
        {
            rejectedLoading = true;
        }
        check(rejectedLoading && expiring.NotificationType == NotificationType.None,
            "Changing an expiring notification to loading throws and preserves its previous mode");
    }

    private static async Task WaitForInstallNotificationAsync(IAppNotificationService notifications)
    {
        for (var attempt = 0; attempt < 100; attempt++)
        {
            if (notifications.GetCurrentNotification()?.UiActions.Any(action => action.Id == "update.install") == true)
                return;
            await Task.Delay(50);
        }
        throw new TimeoutException("The completed update download did not become installable.");
    }

    private async Task CheckInstallOnExitToggleAsync(
        Action<bool, string> check,
        IAppNotificationService notifications,
        FlowBlox.Core.Models.Components.OptionElement installOnExit)
    {
        var previousDirectory = GlobalPaths.UserDataDirectory;
        var settingsDirectory = Path.Combine(global::FlowBlox.AvaloniaDesktop.App.StartupOptions.WorkspaceDirectory, "notification-settings");
        try
        {
            GlobalPaths.UseUserDataDirectory(settingsDirectory);
            await Task.Delay(50);
            var notification = notifications.GetCurrentNotification();
            var toggle = _window.FindControl<ItemsControl>("NotificationOptions")
                .GetVisualDescendants().OfType<ToggleSwitch>().Single();
            check(toggle.IsChecked == false, "A downloaded update shows the current install-on-exit preference");
            using (var screenshot = CaptureDesktopWindow())
                screenshot.Save(Path.Combine(global::FlowBlox.AvaloniaDesktop.App.StartupOptions.WorkspaceDirectory, "downloaded-update-options.png"));
            foreach (var enabled in new[] { true, false })
            {
                toggle.SetCurrentValue(ToggleSwitch.IsCheckedProperty, enabled);
                await Task.Delay(30);
                var storedSetting = XDocument.Load(GlobalPaths.GlobalConfigurationXml).Root
                    .Elements("option_element")
                    .Single(element => (string)element.Attribute("name") == OptionsConstants.UpdatesInstallOnExit);
                check(installOnExit.GetValueBoolean() == enabled
                        && bool.Parse((string)storedSetting.Attribute("value")) == enabled
                        && ReferenceEquals(notifications.GetCurrentNotification(), notification)
                        && notification.UiActions.Single().Command.CanExecute(null),
                    "Toggling install-on-exit " + enabled + " saves the preference and keeps immediate installation available");
            }
        }
        finally
        {
            GlobalPaths.UseUserDataDirectory(previousDirectory);
        }
    }
}

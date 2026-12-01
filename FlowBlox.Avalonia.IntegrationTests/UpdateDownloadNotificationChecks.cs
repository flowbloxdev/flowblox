using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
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
            check(available.ActionType == AppNotificationActionType.DownloadUpdateInstaller && service.DownloadCount == 0
                    && available.Message.Contains("30.1.0"),
                "Disabling automatic downloads offers the target version without starting a download");

            _window.FindControl<Button>("NotificationAction").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await service.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await CheckActiveDownloadNotificationAsync(check, notifications, "30.1.0", "manual");
            service.CompleteDownload("synthetic-missing-installer.msi");
            await WaitForInstallNotificationAsync(notifications);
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
            check(notifications.GetCurrentNotification().ActionType == AppNotificationActionType.InstallDownloadedUpdate
                    && notifications.GetCurrentNotification().Message.Contains("30.2.0"),
                "A completed automatic download offers installation of the target version");
            await _window.CheckForUpdatesAsync(false);
            check(service.DownloadCount == 2 && notifications.GetCurrentNotification().ActionType == AppNotificationActionType.InstallDownloadedUpdate,
                "A completed matching package is reused without another automatic download");
            await CheckUpdatePreparationDialogsAsync(check);

            service.Prepare(new Version(30, 3, 0));
            var failedCheck = _window.CheckForUpdatesAsync(false);
            await service.DownloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            service.CompleteDownload(null);
            await failedCheck;
            check(notifications.GetCurrentNotification().ActionType == AppNotificationActionType.DownloadUpdateInstaller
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
                && notification.ActionType == AppNotificationActionType.None && notification.Message.Contains(version)
                && notification.ExpiresUtc == null && !_window.FindControl<Button>("NotificationAction").IsVisible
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
            if (notifications.GetCurrentNotification()?.ActionType == AppNotificationActionType.InstallDownloadedUpdate)
                return;
            await Task.Delay(50);
        }
        throw new TimeoutException("The completed update download did not become installable.");
    }
}

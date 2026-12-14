using System;
using System.Diagnostics;
using System.Threading.Tasks;
using FlowBlox.AvaloniaDesktop.Commands;
using FlowBlox.AvaloniaDesktop.Resources;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.AvaloniaDesktop.Services.Updates;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private async Task CheckPortableUpdatesAsync(bool showMessageWhenNoUpdate)
    {
        try
        {
            var service = global::FlowBlox.AvaloniaDesktop.App.StartupOptions.PortableReleaseService
                ?? new GitHubReleaseService();
            var version = await service.GetLatestPortableVersionAsync();
            var current = FlowBloxVersionHelper.ParseComparableVersion(typeof(AppWindow).Assembly.GetName().Version?.ToString());
            if (version != null && FlowBloxVersionHelper.ParseComparableVersion(version.ToString()) > current)
            {
                _appNotificationService.Publish(new AppNotification
                {
                    Id = UpdateNotificationId,
                    Message = string.Format(FlowBloxResourceUtil.GetLocalizedString(
                        "AppWindow_Notification_PortableUpdate_Message", typeof(FlowBloxMainUITexts)), version),
                    ExpiresUtc = DateTimeOffset.UtcNow.Add(DefaultNotificationLifetime),
                    UiActions =
                    [
                        new NotificationUiAction
                        {
                            Id = "update.release",
                            Text = FlowBloxResourceUtil.GetLocalizedString(
                                "AppWindow_Notification_PortableUpdate_Action", typeof(FlowBloxMainUITexts)),
                            Command = new AsyncActionCommand(() => OpenPortableReleaseAsync(version))
                        }
                    ]
                });
                return;
            }

            _appNotificationService.Dismiss(UpdateNotificationId);
            if (showMessageWhenNoUpdate)
                PublishUpdateStatusNotification(FlowBloxResourceUtil.GetLocalizedString(
                    "AppWindow_UpdateCheck_NoUpdates_Message", typeof(FlowBloxMainUITexts)));
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to check the latest portable GitHub release.", exception);
            if (showMessageWhenNoUpdate)
                PublishUpdateStatusNotification(FlowBloxResourceUtil.GetLocalizedString(
                    "AppWindow_UpdateCheck_Error_Message", typeof(FlowBloxMainUITexts)));
        }
    }

    private static Task OpenPortableReleaseAsync(Version version)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(GitHubReleaseService.GetReleaseUrl(version))
            {
                UseShellExecute = true
            });
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to open the portable GitHub release page.", exception);
        }

        return Task.CompletedTask;
    }
}

using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Logging;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private void AppNotificationService_NotificationsChanged(object sender, EventArgs e)
    {
        RefreshNotificationBar();
    }

    private void RefreshNotificationBar()
    {
        if (InvokeRequired)
        {
            BeginInvoke(new Action(RefreshNotificationBar));
            return;
        }

        _appNotificationService.RemoveExpiredNotifications();
        var notification = _appNotificationService.GetCurrentNotification();
        NotificationBar.IsVisible = notification != null;
        NotificationMessage.Text = notification?.Message ?? string.Empty;
        this.FindControl<ItemsControl>("NotificationActions").ItemsSource = notification?.UiActions;
        var options = this.FindControl<ItemsControl>("NotificationOptions");
        options.ItemsSource = notification?.UiOptions;
        options.IsVisible = notification?.UiOptions.Count > 0;
        ApplyNotificationAppearance(notification);
    }

    private void NotificationToggle_IsCheckedChanged(object sender, RoutedEventArgs e)
    {
        var toggle = sender as ToggleSwitch;
        if (toggle == null)
            return;

        var option = toggle.DataContext as NotificationToggleOption;
        if (option == null)
            return;

        try
        {
            option.TrySetChecked(toggle.IsChecked == true);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to apply a notification option.", exception);
        }

        toggle.SetCurrentValue(ToggleSwitch.IsCheckedProperty, option.IsChecked);
    }
}

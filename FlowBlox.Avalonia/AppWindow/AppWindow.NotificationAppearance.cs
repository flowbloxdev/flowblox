using Avalonia.Controls;
using Avalonia.Media;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Attributes;
using FlowBlox.Core;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private static readonly Geometry NotificationErrorGeometry = SvgIconGeometry.Parse(FlowBloxIcons.alert_circle_outline);
    private static readonly Geometry NotificationWarningGeometry = SvgIconGeometry.Parse(FlowBloxIcons.alert_outline);
    private static readonly Geometry NotificationInfoGeometry = SvgIconGeometry.Parse(FlowBloxIcons.information_outline);

    private void ApplyNotificationAppearance(AppNotification notification)
    {
        var (background, accent, foreground, icon) = (notification?.NotificationType, notification?.Priority) switch
        {
            (NotificationType.Error, _) => ("#492B2E", "#E48383", "#FFE8E8", NotificationErrorGeometry),
            (_, AppNotificationPriority.Important) => ("#513918", "#FFB547", "#FFF4DD", NotificationInfoGeometry),
            (NotificationType.Warning, _) => ("#463D26", "#E4BC68", "#FFF2D3", NotificationWarningGeometry),
            _ => ("#263B46", "#568FA5", "#EDF5F8", NotificationInfoGeometry)
        };

        NotificationBar.Background = Brush.Parse(background);
        NotificationBar.BorderBrush = Brush.Parse(accent);
        NotificationMessage.Foreground = Brush.Parse(foreground);
        NotificationBar.Resources["NotificationBackground"] = Brush.Parse(background);
        NotificationBar.Resources["NotificationAccent"] = Brush.Parse(accent);
        NotificationBar.Resources["NotificationForeground"] = Brush.Parse(foreground);
        var notificationIcon = this.FindControl<PathIcon>("NotificationIcon");
        notificationIcon.Data = icon;
        notificationIcon.Foreground = Brush.Parse(accent);
        var loading = notification?.NotificationType == NotificationType.Loading;
        notificationIcon.IsVisible = !loading;
        var notificationLoader = this.FindControl<global::Avalonia.Controls.Shapes.Path>("NotificationLoader");
        notificationLoader.IsVisible = loading;
        notificationLoader.Stroke = Brush.Parse(accent);
        notificationLoader.Classes.Set("loading", loading);
    }
}

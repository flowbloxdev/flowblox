using System;
using FlowBlox.Core.Attributes;

namespace FlowBlox.AvaloniaDesktop.Services
{
    public enum AppNotificationActionType
    {
        None = 0,
        DownloadUpdateInstaller = 1,
        InstallDownloadedUpdate = 2
    }

    public class AppNotification
    {
        private NotificationType _notificationType;
        private DateTimeOffset? _expiresUtc;

        public string Id { get; set; }

        public string Message { get; set; }

        public NotificationType NotificationType
        {
            get => _notificationType;
            set
            {
                if (value == NotificationType.Loading && _expiresUtc.HasValue)
                    throw new InvalidOperationException("Loading notifications cannot have an expiration.");

                _notificationType = value;
            }
        }

        public string ActionText { get; set; }

        public AppNotificationActionType ActionType { get; set; }

        public string ActionData { get; set; }

        public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

        public DateTimeOffset? ExpiresUtc
        {
            get => _expiresUtc;
            set
            {
                if (value.HasValue && _notificationType == NotificationType.Loading)
                    throw new InvalidOperationException("Loading notifications cannot have an expiration.");

                _expiresUtc = value;
            }
        }

        public bool IsExpired => ExpiresUtc.HasValue && DateTimeOffset.UtcNow >= ExpiresUtc.Value;
    }
}

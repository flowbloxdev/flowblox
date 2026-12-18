using System;
using System.Collections.Generic;
using FlowBlox.Core.Attributes;

namespace FlowBlox.AvaloniaDesktop.Services
{
    public class AppNotification
    {
        private const string LoadingExpirationError =
            "Loading notifications cannot have an expiration. " +
            "Replace the loading notification with a success or error notification when the operation completes.";

        private NotificationType _notificationType;
        private DateTimeOffset? _expiresUtc;

        public string Id { get; set; }

        public string Message { get; set; }

        public AppNotificationPriority Priority { get; set; }

        public NotificationType NotificationType
        {
            get => _notificationType;
            set
            {
                if (value == NotificationType.Loading && _expiresUtc.HasValue)
                    throw new InvalidOperationException(LoadingExpirationError);

                _notificationType = value;
            }
        }

        public IReadOnlyList<NotificationUiAction> UiActions { get; set; } = [];

        public IReadOnlyList<NotificationUiOption> UiOptions { get; set; } = [];

        public DateTimeOffset CreatedUtc { get; set; } = DateTimeOffset.UtcNow;

        public DateTimeOffset? ExpiresUtc
        {
            get => _expiresUtc;
            set
            {
                if (value.HasValue && _notificationType == NotificationType.Loading)
                    throw new InvalidOperationException(LoadingExpirationError);

                _expiresUtc = value;
            }
        }

        public bool IsExpired => ExpiresUtc.HasValue && DateTimeOffset.UtcNow >= ExpiresUtc.Value;
    }
}

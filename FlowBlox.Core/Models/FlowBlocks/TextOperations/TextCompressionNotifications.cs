using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Models.FlowBlocks.TextOperations;

public enum TextCompressionNotifications
{
    [FlowBloxNotification(NotificationType = NotificationType.Error)]
    [Display(Name = "Text compression failed")]
    CompressionFailed,

    [FlowBloxNotification(NotificationType = NotificationType.Error)]
    [Display(Name = "Text decompression failed")]
    DecompressionFailed
}

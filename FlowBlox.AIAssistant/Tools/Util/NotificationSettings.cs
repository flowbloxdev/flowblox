using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Util;

internal static class NotificationSettings
{
    public static IEnumerable<Enum> GetNotifications(BaseFlowBlock block) => block.NotificationTypes
        .SelectMany(type => Enum.GetValues(type).Cast<Enum>());

    public static string Key(Enum notification) => notification.GetType().FullName + "." + notification;

    public static NotificationType DefaultLevel(Enum notification) => notification.GetType()
        .GetMember(notification.ToString()).Single()
        .GetCustomAttribute<FlowBloxNotificationAttribute>()!.NotificationType;

    public static JObject Read(BaseFlowBlock block)
    {
        return new JObject
        {
            ["flowBlockName"] = block.Name,
            ["levels"] = new JArray("None", "Warning", "Error"),
            ["notifications"] = new JArray(GetNotifications(block).Select(notification => new JObject
            {
                ["key"] = Key(notification),
                ["message"] = notification.GetDisplayName(),
                ["defaultLevel"] = DefaultLevel(notification).ToString(),
                ["level"] = block.GetCurrentNotificationType(notification).ToString(),
                ["overridden"] = block.GetCurrentNotificationType(notification) != DefaultLevel(notification)
            }))
        };
    }
}

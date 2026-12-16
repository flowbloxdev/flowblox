using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.Attributes;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler;

[ToolPurpose("Update or reset FlowBlock notification severity; supports multiple keys.")]
internal sealed class UpdateNotificationSettingsHandler : ToolHandlerBase
{
    public override string Name => "UpdateNotificationSettings";
        public override bool ChangesActiveProject => true;
    public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
        Name,
        "Updates notification overrides from GetNotificationSettings. Supply updates or a single key. reset=true restores the enum default; otherwise level is None, Warning or Error. All changes are validated before applying. Use BatchExecuteToolRequests across blocks.",
        new JObject
        {
            ["flowBlockName"] = "string",
            ["updates"] = "[{key,level?,reset?}]?",
            ["key"] = "string?",
            ["level"] = "string?",
            ["reset"] = "boolean?"
        });

    public override Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
    {
        var name = args.Value<string>("flowBlockName");
        var block = ToolHandlerUtilities.GetRegistry().GetFlowBlocks()
            .FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        if (block == null)
            return Task.FromResult(ToolHandlerUtilities.Fail($"FlowBlock '{name}' was not found."));

        ToolHandlerUtilities.CurrentComponentContext?.EnsureWritable(block);
        var updates = args["updates"] as JArray;
        if (updates != null && args["key"] != null)
            return Task.FromResult(ToolHandlerUtilities.Fail("Supply updates or key, not both."));
        updates ??= args["key"] == null ? [] : new JArray(args);
        if (updates.Count == 0)
            return Task.FromResult(ToolHandlerUtilities.Fail("At least one notification update is required."));

        var notifications = NotificationSettings.GetNotifications(block)
            .ToDictionary(NotificationSettings.Key, StringComparer.Ordinal);
        var planned = new Dictionary<Enum, NotificationType>();
        foreach (var update in updates.OfType<JObject>())
        {
            ct.ThrowIfCancellationRequested();
            var key = update.Value<string>("key") ?? string.Empty;
            if (!notifications.TryGetValue(key, out var notification))
                return Task.FromResult(ToolHandlerUtilities.Fail($"Unknown notification key '{key}'. Call GetNotificationSettings first."));

            var reset = update.Value<bool?>("reset") == true;
            var levelText = update.Value<string>("level");
            if (reset && levelText != null)
                return Task.FromResult(ToolHandlerUtilities.Fail("A reset cannot also specify a level."));
            var level = NotificationSettings.DefaultLevel(notification);
            if (!reset && (!Enum.TryParse(levelText, true, out level)
                || level is not (NotificationType.None or NotificationType.Warning or NotificationType.Error)))
                return Task.FromResult(ToolHandlerUtilities.Fail("level must be None, Warning or Error, or use reset=true."));
            if (!planned.TryAdd(notification, level))
                return Task.FromResult(ToolHandlerUtilities.Fail($"Duplicate notification key '{key}'."));
        }
        if (planned.Count != updates.Count)
            return Task.FromResult(ToolHandlerUtilities.Fail("Each update must be an object with a notification key."));

        foreach (var change in planned)
            block.OverrideNotificationType(change.Key, change.Value);
        block.OnAfterSave();
        return Task.FromResult(ToolHandlerUtilities.Ok(NotificationSettings.Read(block)));
    }
}

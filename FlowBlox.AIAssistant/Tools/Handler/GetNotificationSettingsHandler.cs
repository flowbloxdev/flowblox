using FlowBlox.AIAssistant.Models;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler;

[ToolPurpose("Read a FlowBlock's notification keys, defaults and current severity.")]
internal sealed class GetNotificationSettingsHandler : ToolHandlerBase
{
    public override string Name => "GetNotificationSettings";
    public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
        Name,
        "Lists all configurable notifications, including defaults without overrides. Keys are used by UpdateNotificationSettings.",
        new JObject { ["flowBlockName"] = "string" });

    public override Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
    {
        var name = args.Value<string>("flowBlockName");
        var block = ToolHandlerUtilities.GetRegistry().GetFlowBlocks()
            .FirstOrDefault(candidate => string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(block == null
            ? ToolHandlerUtilities.Fail($"FlowBlock '{name}' was not found.")
            : ToolHandlerUtilities.Ok(NotificationSettings.Read(block)));
    }
}

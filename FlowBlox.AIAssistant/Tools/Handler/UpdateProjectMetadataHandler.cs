using FlowBlox.AIAssistant.Models;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler;

[ToolPurpose("Configure project sessions.")]
internal sealed class UpdateProjectMetadataHandler : ToolHandlerBase
{
    public override AssistantScope Scope => AssistantScope.Project;
    public override string Name => "UpdateProjectMetadata";
    public override bool ChangesActiveProject => true;

    public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
        Name,
        "Sets EnableSessions on the current project.",
        new JObject { ["enableSessions"] = "boolean" });

    public override Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (args["enableSessions"]?.Type != JTokenType.Boolean)
            return Task.FromResult(ToolHandlerUtilities.Fail("enableSessions must be a boolean."));

        var project = ToolHandlerUtilities.GetProject();
        project.EnableSessions = args.Value<bool>("enableSessions");
        return Task.FromResult(ToolHandlerUtilities.Ok(new JObject { ["enableSessions"] = project.EnableSessions }));
    }
}

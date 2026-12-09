namespace FlowBlox.Integrations.Models;

public sealed class SkillRequest
{
    public string Operation { get; set; } = "invoke";
    public string Provider { get; set; } = "alexa";
    public string ExternalUserId { get; set; } = string.Empty;
    public string RequestId { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public CommandInvocation Payload { get; set; } = new();
}
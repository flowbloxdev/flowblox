namespace FlowBlox.Integrations.Models;

public sealed class SkillJob
{
    public string Id { get; set; } = string.Empty;
    public string Owner { get; set; } = string.Empty;
    public DateTimeOffset ExpiresUtc { get; set; }
    public CommandInvocation Payload { get; set; } = new();
}
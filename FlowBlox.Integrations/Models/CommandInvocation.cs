namespace FlowBlox.Integrations.Models;

public sealed class CommandInvocation
{
    public string Locale { get; set; } = "en-US";
    public string CommandName { get; set; } = string.Empty;
    public string? DialogId { get; set; }
    public string? Answer { get; set; }
    public bool Confirmed { get; set; }
    public Dictionary<string, string> Inputs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
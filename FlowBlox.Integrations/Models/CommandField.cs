namespace FlowBlox.Integrations.Models;

public sealed class CommandField
{
    public string Name { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public bool Required { get; set; }
    public bool Secret { get; set; }
    public List<string> AllowedValues { get; set; } = [];
}
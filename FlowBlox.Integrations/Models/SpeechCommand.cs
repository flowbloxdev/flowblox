namespace FlowBlox.Integrations.Models;

public sealed class SpeechCommand
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public string Aliases { get; set; } = string.Empty;
    public Guid ProfileId { get; set; }
    public bool Enabled { get; set; }
    public bool RequireConfirmation { get; set; }
}
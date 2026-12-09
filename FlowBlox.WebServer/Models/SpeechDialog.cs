using FlowBlox.Integrations;
using FlowBlox.Integrations.Models;
namespace FlowBlox.WebServer.Models;

public sealed class SpeechDialog
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Locale { get; set; } = SpeechLanguage.DefaultLocale;
    public string Owner { get; set; } = string.Empty;
    public Guid ProjectGuid { get; set; }
    public Guid CommandId { get; set; }
    public string Fingerprint { get; set; } = string.Empty;
    public DateTimeOffset ExpiresUtc { get; set; } = DateTimeOffset.UtcNow.AddMinutes(5);
    public string? PendingField { get; set; }
    public bool AwaitingConfirmation { get; set; }
    public Dictionary<string, string> Inputs { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
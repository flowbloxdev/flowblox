namespace FlowBlox.WebServer.Models;

public sealed class SpeechConnectionSettings
{
    public string Endpoint { get; set; } = string.Empty;
    public string InstallationId { get; set; } = string.Empty;
    public string InstallationToken { get; set; } = string.Empty;
    public string LocalApiToken { get; set; } = string.Empty;
}
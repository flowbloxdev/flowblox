namespace FlowBlox.Integrations.Models;

public sealed class SpeechProjectConfiguration
{
    public Guid ProjectGuid { get; set; }
    public string CatalogProjectId { get; set; } = string.Empty;
    public List<SpeechCommand> Commands { get; set; } = [];
    public List<SpeechParameter> Parameters { get; set; } = [];
}
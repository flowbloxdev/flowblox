namespace FlowBlox.Core.Util.Projects;

internal sealed class ProjectSpaceCacheEntry
{
    public long? Revision { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string Fingerprint { get; set; }
    public string ContentHash { get; set; }
    public string Content { get; set; }
}

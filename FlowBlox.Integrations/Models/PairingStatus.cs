namespace FlowBlox.Integrations.Models;

public sealed class PairingStatus
{
    public string? PairingId { get; set; }
    public string? Code { get; set; }
    public string? ComparisonCode { get; set; }
    public DateTimeOffset? ExpiresUtc { get; set; }
    public bool Claimed { get; set; }
    public bool Confirmed { get; set; }
}
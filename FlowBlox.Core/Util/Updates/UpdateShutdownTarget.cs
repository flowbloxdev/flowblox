using System;

namespace FlowBlox.Core.Util.Updates;

public sealed class UpdateShutdownTarget
{
    public int ProcessId { get; set; }

    public DateTime? StartedUtc { get; set; }

    public string? Name { get; set; }

    public string? ServiceName { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(ServiceName)
        ? Name + " (PID " + ProcessId + ")"
        : Name + " [" + ServiceName + "]";
}

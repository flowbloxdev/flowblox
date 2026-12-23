using FlowBlox.Core.Enums;

namespace FlowBlox.Core.Models.FlowBlocks.SequenceFlow.ExecuteProject;

internal sealed class ExecuteProjectTarget
{
    public string File { get; init; }
    public string Guid { get; init; }
    public string Endpoint { get; init; }
    public ProjectSpaceVersionSource VersionSource { get; init; }
    public int? Version { get; init; }
    public string LocalWorkingFile { get; init; }

    public string CacheKey
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Guid))
                return $"SPACE|{Endpoint}|{Guid}|{VersionSource}|{Version}|{LocalWorkingFile}";

            if (string.IsNullOrWhiteSpace(File))
                return string.Empty;

            return $"FILE|{Path.GetFullPath(File)}";
        }
    }
}

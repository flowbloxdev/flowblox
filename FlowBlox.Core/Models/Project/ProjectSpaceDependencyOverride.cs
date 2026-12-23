using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project.Launcher;

namespace FlowBlox.Core.Models.Project;

/// <summary>
/// Local dependency selection for a project and its child runners.
/// </summary>
public sealed class ProjectSpaceDependencyOverride
{
    public ProjectSpaceVersionSource Source { get; init; }
    public int? Version { get; init; }
    public string LocalWorkingFile { get; init; }
    public ProjectSpaceWorkingCopyMode WorkingCopyMode { get; init; }

    public string? ResolveLocalWorkingFile(string endpoint, string targetGuid)
    {
        if (Source != ProjectSpaceVersionSource.Working || WorkingCopyMode != ProjectSpaceWorkingCopyMode.PreferLocal)
            return null;

        if (File.Exists(LocalWorkingFile))
        {
            var target = new ProjectShortcut { ProjectSpaceGuid = targetGuid, ApiEndpoint = endpoint };
            var candidate = ProjectShortcut.FromFile(LocalWorkingFile);
            if (!candidate.ProjectSpaceVersion.HasValue && target.FindLocalVariants([candidate]).Count > 0)
                return candidate.ProjectFile;
        }

        return null;
    }

    public static string Key(string endpoint, string guid, Guid caller, int? callerVersion, string blockName)
    {
        var normalizedEndpoint = endpoint.Trim().TrimEnd('/').ToUpperInvariant();
        var targetProjectGuid = Guid.Parse(guid).ToString("N");
        var callerProjectGuid = caller.ToString("N");

        return string.Join('|', normalizedEndpoint, targetProjectGuid, callerProjectGuid, callerVersion?.ToString(), blockName);
    }

    internal static Dictionary<string, ProjectSpaceDependencyOverride> ForCopiedProject(
        Dictionary<string, ProjectSpaceDependencyOverride> overrides,
        Guid previousGuid,
        int? previousVersion,
        Guid newGuid)
    {
        var copy = new Dictionary<string, ProjectSpaceDependencyOverride>();
        foreach (var (key, value) in overrides)
        {
            var parts = key.Split('|', 5);
            var isRootCall = parts.Length == 5 && parts[2] == previousGuid.ToString("N")
                && parts[3] == (previousVersion?.ToString() ?? string.Empty);
            copy[isRootCall ? $"{parts[0]}|{parts[1]}|{newGuid:N}||{parts[4]}" : key] = value;
        }

        return copy;
    }
}

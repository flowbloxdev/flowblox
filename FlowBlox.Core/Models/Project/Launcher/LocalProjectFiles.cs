using System.IO.Enumeration;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Util;

namespace FlowBlox.Core.Models.Project.Launcher;

public static class LocalProjectFiles
{
    public static IEnumerable<string> Enumerate(string directory)
    {
        if (!Directory.Exists(directory))
            return Array.Empty<string>();

        var excludedFolders = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ProjectsExcludedFolders)
            .PersistentValue.Split([',', ';', ' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return new FileSystemEnumerable<string>(
            directory,
            (ref FileSystemEntry entry) => entry.ToFullPath(),
            new EnumerationOptions
            {
                RecurseSubdirectories = true,
                IgnoreInaccessible = true,
                AttributesToSkip = FileAttributes.ReparsePoint
            })
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                !entry.IsDirectory && entry.FileName.EndsWith(".fbprj", StringComparison.OrdinalIgnoreCase),
            ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                !excludedFolders.Contains(entry.FileName.ToString())
        };
    }
}

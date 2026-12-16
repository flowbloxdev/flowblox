using System.IO.Enumeration;
using FlowBlox.Core.Extensions;

namespace FlowBlox.Core.Models.Project.Launcher;

public static class LocalProjectFiles
{
    public static IEnumerable<string> Enumerate(string directory)
    {
        if (!Directory.Exists(directory))
            return Array.Empty<string>();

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
                !entry.FileName.ToString().IsBackupFolder()
        };
    }
}

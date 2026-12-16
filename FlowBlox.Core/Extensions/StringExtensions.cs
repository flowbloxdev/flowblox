using System.Text.RegularExpressions;

namespace FlowBlox.Core.Extensions;

public static class StringExtensions
{
    private static readonly Regex BackupFolderPattern = new(
        "backup",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// Checks a directory name for a backup marker. Pass the folder name without its parent path.
    /// </summary>
    public static bool IsBackupFolder(this string? folderName)
    {
        return !string.IsNullOrEmpty(folderName) && BackupFolderPattern.IsMatch(folderName);
    }
}

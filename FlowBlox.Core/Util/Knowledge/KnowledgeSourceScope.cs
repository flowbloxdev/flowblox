using System.Text.RegularExpressions;

namespace FlowBlox.Core.Util.Knowledge;

internal sealed class KnowledgeSourceScope
{
    private static readonly Regex FolderReference = new(
        """\b(?:im|in|aus|unter|from|under)\s+(?:(?:dem|einem|the)\s+)?(?:Ordner|Verzeichnis|folder|directory)\s+(?:`(?<path>[^`\r\n]+)`|"(?<path>[^"\r\n]+)"|'(?<path>[^'\r\n]+)'|(?<bare>(?<path>[^\s,;!?"'`]+)))""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private readonly string _folder;
    private readonly bool _isAbsolute;

    private KnowledgeSourceScope(string folder, bool isExplicitPath)
    {
        _isAbsolute = folder.StartsWith('/') || (folder.Length >= 3 && folder[1..3] == ":/");
        _folder = folder.Trim('/');
        IsExplicitPath = isExplicitPath;
    }

    internal bool IsExplicitPath { get; }

    internal static KnowledgeSourceScope? FromQuestion(string? question)
    {
        if (string.IsNullOrWhiteSpace(question))
            return null;

        var match = FolderReference.Match(question);
        if (!match.Success)
            return null;

        var isBare = match.Groups["bare"].Success;
        var path = match.Groups["path"].Value.Trim().Replace('\\', '/');
        if (isBare)
            path = path.TrimEnd('.');

        return string.IsNullOrWhiteSpace(path.Trim('/'))
            ? null
            : new KnowledgeSourceScope(path, !isBare || path.Contains('/'));
    }

    internal bool Contains(string sourceId)
    {
        if (sourceId.Contains("://", StringComparison.Ordinal))
            return false;

        var path = sourceId.Replace('\\', '/');
        var lastSeparator = path.LastIndexOf('/');
        if (lastSeparator < 0)
            return false;

        var directory = "/" + path[..lastSeparator].Trim('/') + "/";
        var folder = "/" + _folder + "/";
        return _isAbsolute
            ? directory.StartsWith(folder, StringComparison.OrdinalIgnoreCase)
            : directory.Contains(folder, StringComparison.OrdinalIgnoreCase);
    }
}

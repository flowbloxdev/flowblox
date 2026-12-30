using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Provider.Placeholders;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Reuses property path-selection policy across desktop frameworks with native separators and path comparison.
/// </summary>
public static class PropertyPathSelection
{
    public static string ResolveInitialDirectory(object target, FlowBloxOpenFromFileSystemAttribute attribute)
    {
        if (target == null || string.IsNullOrWhiteSpace(attribute?.InitialDirectoryMethod))
            return string.Empty;
        var method = target.GetType().GetMethod(attribute.InitialDirectoryMethod,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (method == null)
            throw new InvalidOperationException($"Initial-directory method '{attribute.InitialDirectoryMethod}' was not found on '{target.GetType().FullName}'.");
        if (method.ReturnType != typeof(string) || method.GetParameters().Length != 0)
            throw new InvalidOperationException($"Initial-directory method '{attribute.InitialDirectoryMethod}' must return string without parameters.");
        return method.Invoke(target, null) as string ?? string.Empty;
    }

    public static string GetInitialDirectory(string currentValue, string initialDirectory)
    {
        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
            return initialDirectory;
        var path = FlowBloxFieldHelper.ReplaceFieldsInString(currentValue);
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;
        if (Directory.Exists(path))
            return path;
        var parent = Path.GetDirectoryName(path);
        return Directory.Exists(parent) ? parent : string.Empty;
    }

    public static string ReplaceKnownPathPrefixes(string selectedPath)
    {
        if (string.IsNullOrWhiteSpace(selectedPath))
            return selectedPath;
        var candidates = new List<(string DirectoryPath, string Placeholder)>();
        var project = FlowBloxProjectManager.Instance.ActiveProject;
        if (project != null)
        {
            candidates.Add((project.ProjectInputDirectory, FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Project, "InputDirectory")));
            candidates.Add((project.ProjectOutputDirectory, FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Project, "OutputDirectory")));
            candidates.Add((project.ProjectDirectory, FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Project, "Directory")));
        }
        var options = FlowBloxOptions.GetOptionInstance();
        foreach (var key in new[] { OptionsConstants.PathsInputDir, OptionsConstants.PathsOutputDir,
            OptionsConstants.AIOnnxQAModelRootDirectory, OptionsConstants.AIOnnxGenAIModelRootDirectory })
        {
            if (options.OptionCollection.TryGetValue(key, out var option))
                candidates.Add((FlowBloxFieldHelper.ReplaceFieldsInString(option.Value), FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Options, key)));
        }
        var selected = Normalize(selectedPath);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        foreach (var candidate in candidates)
        {
            var directory = Normalize(candidate.DirectoryPath);
            if (string.IsNullOrWhiteSpace(directory))
                continue;
            if (selected.Equals(directory, comparison))
                return candidate.Placeholder;
            var prefix = IOUtil.EnsureTrailingDirectorySeparator(directory);
            if (selected.StartsWith(prefix, comparison))
                return candidate.Placeholder + Path.DirectorySeparatorChar + selected.Substring(prefix.Length);
        }
        return selectedPath;
    }

    private static string Normalize(string path)
    {
        var normalized = IOUtil.NormalizePath(path);
        var root = Path.GetPathRoot(normalized);
        return normalized.Length > (root?.Length ?? 0) ? normalized.TrimEnd(Path.DirectorySeparatorChar) : normalized;
    }
}

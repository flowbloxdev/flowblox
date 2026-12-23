using System.Globalization;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util;

namespace FlowBlox.UICore.ViewModels.PSProjects;

internal static class ProjectSpaceOpenVersionPreference
{
    internal static ProjectSpaceVersionSource DefaultSource(bool mine) => mine
        ? ProjectSpaceVersionSource.Working
        : ProjectSpaceVersionSource.LatestStableOrWorking;

    internal static object Read(bool mine, string endpoint, FbProjectResult project)
    {
        var storedValue = FlowBloxOptions.GetOptionInstance().GetOption(OptionKey(mine)).PersistentValue;
        if (storedValue == nameof(ProjectSpaceVersionSource.Working))
            return ProjectSpaceVersionSource.Working;
        if (storedValue == nameof(ProjectSpaceVersionSource.LatestStableOrWorking))
            return ProjectSpaceVersionSource.LatestStableOrWorking;

        var prefix = StableVersionPrefix(endpoint, project);
        if (prefix != null && storedValue.StartsWith(prefix, StringComparison.Ordinal)
            && int.TryParse(storedValue.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var versionNumber))
        {
            var version = project.Versions?.FirstOrDefault(candidate =>
                candidate.VersionNumber == versionNumber && candidate.HasContent != false);
            if (version != null)
                return version;
        }

        return DefaultSource(mine);
    }

    internal static void Save(bool mine, string endpoint, FbProjectResult project, object choice)
    {
        string? value = null;
        if (choice is ProjectSpaceVersionSource.Working or ProjectSpaceVersionSource.LatestStableOrWorking)
            value = choice.ToString();
        else if (choice is FbProjectVersionResult version && StableVersionPrefix(endpoint, project) is string prefix)
            value = prefix + version.VersionNumber.ToString(CultureInfo.InvariantCulture);

        if (value == null)
            return;

        var options = FlowBloxOptions.GetOptionInstance();
        var option = options.GetOption(OptionKey(mine));
        if (string.Equals(option.PersistentValue, value, StringComparison.Ordinal))
            return;

        option.PersistentValue = value;
        options.Save();
    }

    private static string? StableVersionPrefix(string endpoint, FbProjectResult project) =>
        Guid.TryParse(project.Guid, out var guid)
            ? $"{nameof(ProjectSpaceVersionSource.Manual)}|{FlowBloxApiUrlNomalizer.Normalize(endpoint)}|{guid:N}|"
            : null;

    private static string OptionKey(bool mine) => mine
        ? OptionsConstants.ProjectSpaceViewOwnOpenVersion
        : OptionsConstants.ProjectSpaceViewPublicOpenVersion;
}

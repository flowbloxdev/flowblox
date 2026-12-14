using System.Reflection;

namespace FlowBlox.Core.Services;

/// <summary>
/// Describes the deployed package independently of user preferences and the working directory.
/// </summary>
public sealed class ApplicationStateService
{
    public static ApplicationStateService Current { get; } = new(
        AppContext.BaseDirectory,
        typeof(ApplicationStateService).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .Any(attribute => attribute.Key == "FlowBloxPortable"
                && string.Equals(attribute.Value, "true", StringComparison.OrdinalIgnoreCase)));

    public string ApplicationDirectory { get; }
    public bool IsPortable { get; }
    public bool SupportsInstallerUpdates => !IsPortable;
    public bool SupportsLocalOnnx => !IsPortable;
    public bool SupportsWebServer => !IsPortable;

    public string UserDataDirectory => IsPortable
        ? Path.Combine(ApplicationDirectory, "userdata")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlowBlox");

    public ApplicationStateService(string applicationDirectory, bool isPortable)
    {
        ApplicationDirectory = Path.GetFullPath(applicationDirectory);
        IsPortable = isPortable;
    }

    /// <summary>
    /// Resolves portable relative paths against the package so moving the folder preserves its data layout.
    /// </summary>
    public string ResolveDataPath(string value)
    {
        if (!IsPortable || string.IsNullOrWhiteSpace(value))
            return value;

        var expandedValue = Environment.ExpandEnvironmentVariables(value);
        return Path.IsPathRooted(expandedValue)
            ? expandedValue
            : Path.GetFullPath(expandedValue, ApplicationDirectory);
    }
}

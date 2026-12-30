using FlowBlox.Core.Util;
using System.Reflection;

namespace FlowBlox.Core.Constants
{
    public class GlobalPaths
    {
        public static string CurrentPath => Assembly.GetExecutingAssembly().GetModules()[0].FullyQualifiedName;
        public static string CurrentDirectory => Path.GetDirectoryName(CurrentPath);
        private const string ConfigurationFileName = "global_configuration.xml";
        private static string _overrideDirectory;

        public static string UserDataDirectory => _overrideDirectory ?? DefaultUserDataDirectory;
        public static string ConfigurationDirectory => _overrideDirectory ?? DefaultConfigurationDirectory;
        public static string GlobalConfigurationXml => Path.Combine(ConfigurationDirectory, ConfigurationFileName);
        public static string RecentProjectsPath => Path.Combine(UserDataDirectory, "recentProjects.json");

        private static readonly string DefaultUserDataDirectory = ResolveUserDataDirectory();
        private static readonly string DefaultConfigurationDirectory = OperatingSystem.IsLinux()
            ? ResolveXdgDirectory("XDG_CONFIG_HOME", ".config")
            : DefaultUserDataDirectory;

        /// <summary>
        /// Selects the desktop user's data directory before a service initializes options or launcher stores.
        /// </summary>
        public static void UseUserDataDirectory(string directory)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(directory);
            _overrideDirectory = IOUtil.GetFullPath(directory);
        }

        internal static string ExistingGlobalConfigurationXml
        {
            get
            {
                var canonical = GlobalConfigurationXml;
                if (!OperatingSystem.IsLinux() || _overrideDirectory != null || File.Exists(canonical))
                    return canonical;

                // Earlier Linux runs stored options alongside data. Save to the config root on the next write.
                return Path.Combine(UserDataDirectory, ConfigurationFileName);
            }
        }

        private static string ResolveXdgDirectory(string variable, params string[] fallback)
        {
            var configured = Environment.GetEnvironmentVariable(variable);
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var baseDirectory = !string.IsNullOrWhiteSpace(configured) && Path.IsPathFullyQualified(configured)
                ? configured
                : Path.Combine([profile, .. fallback]);
            return Path.Combine(baseDirectory, "FlowBlox");
        }

        private static string ResolveUserDataDirectory()
        {
            if (OperatingSystem.IsLinux())
                return ResolveXdgDirectory("XDG_DATA_HOME", ".local", "share");

            var directory = Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData,
                Environment.SpecialFolderOption.DoNotVerify);
            if (string.IsNullOrWhiteSpace(directory))
            {
                var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                directory = Path.Combine(profile, ".local", "share");
            }
            return Path.Combine(directory, "FlowBlox");
        }
    }
}

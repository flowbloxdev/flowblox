namespace FlowBlox.Core.Util;

/// <summary>
/// Provides the effective FlowBlox version for the current process.
/// </summary>
public static class FlowBloxApplicationVersion
{
    public const string OverrideArgument = "--app-version";

    private static Version? _override;
    private static readonly Version AssemblyVersion =
        typeof(FlowBloxApplicationVersion).Assembly.GetName().Version ?? new Version(1, 0, 0, 0);

    public static Version GetVersion() => _override ?? AssemblyVersion;

    internal static Version? Override => _override;

    internal static Version GetComponentVersion(Type componentType) =>
        componentType.Assembly == typeof(FlowBloxApplicationVersion).Assembly
            ? GetVersion()
            : componentType.Assembly.GetName().Version ?? AssemblyVersion;

    /// <summary>
    /// Applies an optional startup override and returns the arguments for the host's command-line parser.
    /// </summary>
    public static string[] ConfigureFromArguments(string[] arguments)
    {
        Version? version = null;
        var remaining = new List<string>();
        for (var index = 0; index < arguments.Length; index++)
        {
            var argument = arguments[index];
            string? value;
            if (string.Equals(argument, OverrideArgument, StringComparison.Ordinal))
            {
                value = index + 1 < arguments.Length ? arguments[++index] : null;
            }
            else if (argument.StartsWith(OverrideArgument + "=", StringComparison.Ordinal))
            {
                value = argument[(OverrideArgument.Length + 1)..];
            }
            else
            {
                remaining.Add(argument);
                continue;
            }

            if (version != null)
                throw new ArgumentException($"{OverrideArgument} may only be specified once.");
            if (!Version.TryParse(value, out var parsed) || parsed.Build < 0 || parsed.Revision >= 0)
                throw new ArgumentException($"{OverrideArgument} requires a version in MAJOR.MINOR.PATCH format.");

            version = new Version(parsed.Major, parsed.Minor, parsed.Build, 0);
        }

        _override = version;
        return remaining.ToArray();
    }
}

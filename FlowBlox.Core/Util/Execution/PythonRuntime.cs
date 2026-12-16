using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Util.ShellExecution;

namespace FlowBlox.Core.Util.Execution;

[Display(Name = "PythonRuntime_DisplayName", ResourceType = typeof(FlowBloxTexts))]
public sealed class PythonRuntime
{
    private static readonly Regex FirstCommand = new(
        """^\s*(?:"(?<program>[^"]+)"|'(?<program>[^']+)'|(?<program>[^\s"'&|<>()]+))(?=\s|$)""",
        RegexOptions.CultureInvariant);

    private static readonly Regex InterpreterName = new(
        @"\A(?:python(?:3(?:\.\d+)?)?|py)(?:\.exe)?\z",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private PythonRuntime()
    {
    }

    internal static void ThrowIfUnavailable(FlowBloxShellExecutionResult result)
    {
        if (result.Success || result.WasCancelled || result.TimedOut || !string.IsNullOrEmpty(result.ExceptionMessage))
            return;

        var program = FirstCommand.Match(result.Command).Groups["program"].Value;
        if (!InterpreterName.IsMatch(Path.GetFileName(program)))
            return;

        var explicitPath = Path.IsPathRooted(program) || 
            program.Contains(Path.DirectorySeparatorChar) || 
            program.Contains(Path.AltDirectorySeparatorChar);

        // The shell distinguishes an unresolved command from a script error. cmd.exe
        // can also return 1 when an explicitly named executable's path does not exist.
        var commandNotFound = OperatingSystem.IsWindows()
            ? result.ExitCode == 9009 || (explicitPath && result.ExitCode == 1)
            : result.ExitCode == 127;

        if (!commandNotFound)
            return;

        var path = explicitPath 
            ? Path.GetFullPath(program, result.WorkingDirectory) 
            : program;

        var executable = ExecutionEnvironmentPrerequisites.FindExecutable(path, result.WorkingDirectory);
        if (executable == null || IsFailedWindowsAlias(result.ExitCode, executable))
            throw new ExecutionEnvironmentPrerequisiteException("Python", typeof(PythonRuntime), program);
    }

    private static bool IsFailedWindowsAlias(int exitCode, string executable)
    {
        if (!OperatingSystem.IsWindows() || exitCode != 9009)
            return false;

        var aliasesDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps");

        return string.Equals(Path.GetDirectoryName(executable), aliasesDirectory, StringComparison.OrdinalIgnoreCase);
    }
}

using CommandLine;
using FlowBlox.CLI.Commands;
using FlowBlox.CLI.Options;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Runner;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Runner.Serialization;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Updates;

namespace FlowBlox.CLI
{
    internal partial class Program
    {
        static int Main(string[] args)
        {
            try
            {
                args = FlowBloxApplicationVersion.ConfigureFromArguments(args);
            }
            catch (ArgumentException exception)
            {
                Console.Error.WriteLine(exception.Message);
                return 2;
            }

            if (args is ["--version"])
            {
                Console.WriteLine(FlowBloxApplicationVersion.GetVersion().ToString(3));
                return 0;
            }

            using var shutdown = new CancellationTokenSource();
            using var shutdownListener = new ApplicationShutdownListener(shutdown.Cancel);
            // Keep the existing execution syntax available while exposing explicit command groups.
            if (args.Length > 0 && args[0].StartsWith('-') && args[0] is not ("--help" or "--version"))
                args = ["run", .. args];

            if (FlowBlox.Core.Services.ApplicationStateService.Current.IsPortable)
            {
                return Parser.Default.ParseArguments<RunProjectOptions, ProjectSpaceOptions, SubFlowOptions>(args)
                    .MapResult(
                        (RunProjectOptions options) => RunWithOptions(options, shutdown.Token),
                        (ProjectSpaceOptions options) => ProjectSpaceCommand.Run(options),
                        (SubFlowOptions options) => SubFlowCommand.Run(options),
                        errors => errors.All(error => error is HelpRequestedError or HelpVerbRequestedError or VersionRequestedError) ? 0 : 2);
            }

            return Parser.Default.ParseArguments<RunProjectOptions, ProjectSpaceOptions, SubFlowOptions, DownloadUpdateOptions, PrepareUpdateOptions>(args)
                .MapResult(
                    (RunProjectOptions options) => RunWithOptions(options, shutdown.Token),
                    (ProjectSpaceOptions options) => ProjectSpaceCommand.Run(options),
                    (SubFlowOptions options) => SubFlowCommand.Run(options),
                    (DownloadUpdateOptions options) => UpdateDownloadCommand.RunAsync(options, shutdown.Token).GetAwaiter().GetResult(),
                    (PrepareUpdateOptions options) => UpdatePreparationCommand.RunAsync(options).GetAwaiter().GetResult(),
                    errors => errors.All(error => error is HelpRequestedError or HelpVerbRequestedError or VersionRequestedError) ? 0 : 2);
        }

        private static int RunWithOptions(RunProjectOptions options, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(options.ProjectFile) && string.IsNullOrWhiteSpace(options.ProjectSpaceGuid))
            {
                WriteColored("Error: --project or --project-space-guid is required.", ConsoleColor.Red);
                return 2;
            }

            if (options.ProjectSpaceVersion.HasValue && string.IsNullOrWhiteSpace(options.ProjectSpaceGuid))
            {
                WriteColored("Error: --project-space-version requires --project-space-guid.", ConsoleColor.Red);
                return 1;
            }

            var request = new RunnerRequest
            {
                ProjectFile = RunnerPathTemplateResolver.Resolve(options.ProjectFile),
                ProjectSpaceGuid = string.IsNullOrWhiteSpace(options.ProjectSpaceGuid) ? null : options.ProjectSpaceGuid,
                ProjectSpaceVersion = options.ProjectSpaceVersion,

                AutoRestart = options.Restart,
                AbortOnWarning = options.AbortOnWarning,

                UserFields = ParseKeyValueArgs(options.DynamicParameters),
                OptionOverrides = ParseKeyValueArgs(options.OptionOverrides)
            };

            void OnRunnerLog(RunnerLogMessage msg)
            {
                var color = GetColorForLogLevel(msg.LogLevel);
                WriteColored($"[{msg.UtcTimestamp:HH:mm:ss}] {msg.LogLevel}: {msg.Message}", color);
            }

            FlowBloxProjectRunner.LogMessageCreated += OnRunnerLog;

            try
            {
                var displayName = !string.IsNullOrWhiteSpace(options.ProjectSpaceGuid)
                    ? $"{options.ProjectSpaceGuid}" + (options.ProjectSpaceVersion.HasValue ? $" (v{options.ProjectSpaceVersion.Value})" : "")
                    : Path.GetFileName(options.ProjectFile);

                WriteColored($"Starting execution of project '{displayName}'...", ConsoleColor.Gray);

                var response = FlowBloxProjectRunner.Run(request, cancellationToken);

                if (!string.IsNullOrWhiteSpace(options.OutputFile))
                {
                    var writtenTo = RunnerJson.WriteFileResolved(options.OutputFile, response,
                        new RunnerPathTemplateContext { ProjectName = response.ProjectName });

                    WriteColored($"Runner response written to: {writtenTo}", ConsoleColor.DarkGray);
                }

                if (!response.Success)
                {
                    WriteColored($"Execution failed (ExitCode={response.ExitCode}).", ConsoleColor.Red);

                    if (!string.IsNullOrWhiteSpace(response.ErrorMessage))
                        WriteColored(response.ErrorMessage, ConsoleColor.Red);

                    if (!options.NonInteractive)
                    {
                        Console.WriteLine();
                        Console.WriteLine("Press any key to exit.");
                        WaitForExitKey(cancellationToken);
                    }

                    return response.ExitCode;
                }

                WriteColored($"Execution completed successfully (ExitCode={response.ExitCode}).", ConsoleColor.Green);

                if (!options.NonInteractive)
                {
                    Console.WriteLine();
                    Console.WriteLine("Press any key to exit.");
                    WaitForExitKey(cancellationToken);
                }

                return response.ExitCode;
            }
            finally
            {
                FlowBloxProjectRunner.LogMessageCreated -= OnRunnerLog;
            }
        }

        private static ConsoleColor GetColorForLogLevel(FlowBloxLogLevel level)
        {
            return level switch
            {
                FlowBloxLogLevel.Error => ConsoleColor.Red,
                FlowBloxLogLevel.Warning => ConsoleColor.DarkYellow,
                FlowBloxLogLevel.Info => ConsoleColor.Gray,
                _ => ConsoleColor.White
            };
        }

        private static void WaitForExitKey(CancellationToken cancellationToken)
        {
            if (Console.IsInputRedirected)
                return;

            while (!cancellationToken.IsCancellationRequested)
            {
                if (Console.KeyAvailable)
                {
                    Console.ReadKey();
                    return;
                }
                if (cancellationToken.WaitHandle.WaitOne(100))
                    return;
            }
        }

        private static void WriteColored(string message, ConsoleColor color)
        {
            var previous = Console.ForegroundColor;
            Console.ForegroundColor = color;
            Console.WriteLine(message);
            Console.ForegroundColor = previous;
        }

        private static Dictionary<string, string> ParseKeyValueArgs(IEnumerable<string> args)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (args == null)
                return dict;

            foreach (var arg in args)
            {
                if (string.IsNullOrWhiteSpace(arg))
                    continue;

                var split = arg.Split(new[] { '=' }, 2);
                if (split.Length != 2)
                    continue;

                var key = split[0].Trim().Trim('\"');
                var value = split[1].Trim().Trim('\"');

                if (string.IsNullOrWhiteSpace(key))
                    continue;

                dict[key] = value;
            }

            return dict;
        }
    }
}

using FlowBlox.Core.Exceptions;
﻿using FlowBlox.Core.Authentication;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Models.Runtime.Debugging;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Runner.Contracts;
using FlowBlox.Core.Runner.Serialization;
using FlowBlox.Core.Util;

namespace FlowBlox.Core.Runner
{
    public static class FlowBloxProjectRunner
    {
        public static event Action<RunnerLogMessage> LogMessageCreated;

        private static void Report(string message, FlowBloxLogLevel level = FlowBloxLogLevel.Info)
        {
            LogMessageCreated?.Invoke(new RunnerLogMessage
            {
                UtcTimestamp = DateTime.UtcNow,
                LogLevel = level,
                Message = message
            });
        }

        private static async Task<FlowBloxProject> OpenProjectFromProjectSpaceAsync(
            string projectGuid,
            int? projectVersion,
            string endpoint,
            bool cacheOnly,
            CancellationToken cancellationToken = default)
        {
            // Auto login
            if (!cacheOnly)
            {
                var flowBloxAutoLoginExecutor = new FlowBloxAutoLoginExecutor();
                await flowBloxAutoLoginExecutor.TryAutoLoginAsync().ConfigureAwait(false);
            }

            // Build Web API client and token
            var baseUrl = string.IsNullOrWhiteSpace(endpoint)
                ? FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value
                : endpoint;

            var webApi = new FlowBloxWebApiService(baseUrl);
            var token = FlowBloxAccountManager.Instance.GetUserToken(baseUrl);

            // Load the project from ProjectSpace
            return await FlowBloxProject.FromProjectSpaceGuidAsync(
                    projectGuid,
                    projectVersion,
                    token,
                    webApi,
                    cacheOnly)
                .ConfigureAwait(false);
        }

        private static FlowBloxProject OpenProjectFromProjectSpace(string projectGuid, int? projectVersion, string endpoint, bool cacheOnly)
        {
            return OpenProjectFromProjectSpaceAsync(projectGuid, projectVersion, endpoint, cacheOnly)
                .GetAwaiter()
                .GetResult();
        }

        /// <summary>
        /// Runs a FlowBlox project in-process. Use RunnerHost for out-of-process sandbox execution.
        /// </summary>
        public static RunnerResponse Run(RunnerRequest request)
        {
            return Run(request, CancellationToken.None);
        }

        /// <summary>
        /// Runs a project with cooperative cancellation for application shutdown.
        /// </summary>
        public static RunnerResponse Run(RunnerRequest request, CancellationToken cancellationToken)
        {
            var response = new RunnerResponse
            {
                StartedUtc = DateTime.UtcNow
            };

            FlowBloxRuntime runtime = null;
            CancellationTokenSource timeoutCts = null;
            CancellationTokenRegistration shutdownRegistration = default;

            try
            {
                if (request == null)
                    throw new ArgumentNullException(nameof(request));

                cancellationToken.ThrowIfCancellationRequested();

                var hasProjectSpace = !string.IsNullOrWhiteSpace(request.ProjectSpaceGuid);
                var hasProjectFile = !string.IsNullOrWhiteSpace(request.ProjectFile);

                if (!hasProjectSpace && !hasProjectFile)
                    throw new ArgumentException("Either ProjectFile or ProjectSpaceGuid must be provided.", nameof(request));

                FlowBloxProject project;

                if (hasProjectSpace)
                {
                    if (request.ProjectSpaceVersion.HasValue)
                        Report($"Loading project from ProjectSpaceGuid '{request.ProjectSpaceGuid}' and Version {request.ProjectSpaceVersion}...");
                    else
                        Report($"Loading project from ProjectSpaceGuid '{request.ProjectSpaceGuid}'...");

                    project = OpenProjectFromProjectSpace(request.ProjectSpaceGuid, request.ProjectSpaceVersion,
                        request.ProjectSpaceEndpoint, request.ProjectSpaceCacheOnly);
                }
                else
                {
                    Report($"Loading project from '{request.ProjectFile}'...");
                    project = FlowBloxProject.FromFile(request.ProjectFile);
                }

                if (project == null)
                    throw new InvalidOperationException("Project could not be loaded.");

                project.ParentInputDirectory = request.ParentInputDirectory;
                project.ParentOutputDirectory = request.ParentOutputDirectory;
                if (request.SessionGuid is Guid sessionGuid && sessionGuid != Guid.Empty)
                    project.SessionGuid = sessionGuid;

                if (request.ProjectSpaceDependencyOverrides != null)
                    project.ProjectSpaceDependencyOverrides = request.ProjectSpaceDependencyOverrides;

                // Ensure options are initialized, then apply overrides.
                var flowBloxOptions = FlowBloxOptions.GetOptionInstance();
                flowBloxOptions.InitDefaults(overwrite: false, project);
                ApplyOptionOverrides(flowBloxOptions, request.OptionOverrides);

                FlowBloxProjectManager.Instance.ActiveProject = project;
                response.ProjectName = project.ProjectName;

                // Apply user field overrides (inputs).
                ApplyUserFieldOverrides(request.UserFields);

                // Create runtime.
                runtime = new FlowBloxRuntime(project)
                {
                    IsNoDesignerMode = true,
                    AutoRestart = request.AutoRestart, // Note: ExecuteProjectFlowBlock/RunnerHost may force this to false before calling the runner.
                    EnableAppNotifications = request.EnableAppNotifications,
                    ExternalDebuggingInformation = MapDebuggingInformation(request.ExternalDebuggingInformation)
                };

                Util.LocalAI.Master.OnnxInferenceClient.Attach(runtime, request.OnnxMasterEndpoint, request.OnnxMasterRegistration);
                runtime.ExecutionEnvironmentPrerequisiteFailed += (_, failure) => AddExecutionEnvironmentPrerequisiteFailure(response, failure);
                shutdownRegistration = cancellationToken.Register(() => runtime.CancelExecution(
                    RuntimeCancellationKind.UserCancellation,
                    "Application shutdown requested."));

                // Collect failure details; the runtime handles errors, and this host may also abort on warnings.
                string abortReason = null;
                string environmentPrerequisiteFailureMessage = null;

                runtime.LogEntryCreated += (rt, msg, level, exception) =>
                {
                    var environmentPrerequisiteFailure = exception as ExecutionEnvironmentPrerequisiteException;
                    var abortOnError = level == FlowBloxLogLevel.Error;
                    var abortOnWarning = request.AbortOnWarning && level == FlowBloxLogLevel.Warning;
                    var isAborting = rt.Aborted || abortOnError || abortOnWarning;

                    if (environmentPrerequisiteFailure != null && isAborting)
                        environmentPrerequisiteFailureMessage ??= environmentPrerequisiteFailure.Message;

                    if (level == FlowBloxLogLevel.Warning)
                    {
                        lock (response.Warnings)
                            response.Warnings.Add(msg);
                    }

                    if (abortReason == null)
                    {
                        if (abortOnError)
                            abortReason = string.IsNullOrWhiteSpace(msg) ? "Execution failed." : msg;

                        if (abortOnWarning)
                            abortReason = string.IsNullOrWhiteSpace(msg) ? "Execution aborted after a warning." : msg;

                        if (abortReason != null)
                        {
                            response.AbortMessage = msg;
                            response.AbortException = exception?.ToString();
                        }
                    }

                    if (abortOnWarning)
                        rt.CancelExecution(RuntimeCancellationKind.AbortOnWarningOrError, abortReason);
                };

                runtime.LogMessageCreated += (_, msg, level) => Report(msg, level);

                StartDebugTimeoutIfConfigured(runtime, out timeoutCts);

                Report($"Execution of project '{project.ProjectName}' started...");
                cancellationToken.ThrowIfCancellationRequested();
                runtime.Execute();

                timeoutCts?.Cancel();

                CollectOutputs(runtime, response);
                TryWriteDebuggingResult(runtime, request.ExternalDebuggingInformation, response);

                response.CancellationKind = runtime.CancellationContext?.CancellationKind;
                response.CancellationReason = runtime.CancellationContext?.Reason;

                if (runtime.Aborted)
                {
                    if (runtime.CancellationContext?.CancellationKind == RuntimeCancellationKind.DebuggingTargetReached)
                    {
                        response.Success = true;
                        response.ExitCode = RunnerExitCodes.Success;
                        response.Warnings.Add(runtime.CancellationContext.Reason);
                        Report(runtime.CancellationContext.Reason, FlowBloxLogLevel.Info);
                    }
                    else
                    {
                        response.Success = false;
                        response.ExitCode = RunnerExitCodes.Aborted;
                        response.ErrorMessage = environmentPrerequisiteFailureMessage ?? abortReason ?? runtime.CancellationContext?.Reason ?? "Execution aborted.";
                        Report(response.ErrorMessage, FlowBloxLogLevel.Warning);
                    }

                    return response;
                }

                response.Success = true;
                response.ExitCode = RunnerExitCodes.Success;

                Report($"Execution of project '{project.ProjectName}' finished.", FlowBloxLogLevel.Info);
                return response;
            }
            catch (InvalidOperationException ex)
            {
                foreach (var failure in ExecutionEnvironmentPrerequisiteFailure.FromException(ex))
                    AddExecutionEnvironmentPrerequisiteFailure(response, failure);

                response.Success = false;
                response.ExitCode = RunnerExitCodes.ValidationError;
                response.ErrorMessage = ex.Message;
                response.Exception = ex.ToString();

                Report(ex.Message, FlowBloxLogLevel.Error);
                return response;
            }
            catch (Exception ex)
            {
                foreach (var failure in ExecutionEnvironmentPrerequisiteFailure.FromException(ex))
                    AddExecutionEnvironmentPrerequisiteFailure(response, failure);

                response.Success = false;
                response.ExitCode = RunnerExitCodes.RuntimeError;
                response.ErrorMessage = ex.Message;
                response.Exception = ex.ToString();

                Report(ex.Message, FlowBloxLogLevel.Error);
                return response;
            }
            finally
            {
                shutdownRegistration.Dispose();
                timeoutCts?.Cancel();
                timeoutCts?.Dispose();
                // The runtime logger is created lazily by the first Report call.
                response.LogfilePath = runtime?.GetLogfilePath();
                response.FinishedUtc = DateTime.UtcNow;
            }
        }

        private static void AddExecutionEnvironmentPrerequisiteFailure(RunnerResponse response, ExecutionEnvironmentPrerequisiteFailure failure)
        {
            lock (response.ExecutionEnvironmentPrerequisiteFailures)
            {
                if (!response.ExecutionEnvironmentPrerequisiteFailures.Any(existing =>
                    existing.QuickStartTargetTypeName == failure.QuickStartTargetTypeName &&
                    existing.QuickStartTargetAssemblyName == failure.QuickStartTargetAssemblyName &&
                    existing.ComponentName == failure.ComponentName))
                {
                    response.ExecutionEnvironmentPrerequisiteFailures.Add(failure);
                }
            }
        }

        private static void StartDebugTimeoutIfConfigured(
            FlowBloxRuntime runtime,
            out CancellationTokenSource timeoutCts)
        {
            timeoutCts = null;

            if (runtime?.ExternalDebuggingInformation == null)
                return;

            var maxRuntimeSeconds = Math.Max(1, runtime.ExternalDebuggingInformation.MaxRuntimeSeconds);
            var cts = new CancellationTokenSource();
            timeoutCts = cts;

            _ = Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(maxRuntimeSeconds), cts.Token).ConfigureAwait(false);

                    if (!cts.IsCancellationRequested && runtime.Running && !runtime.Aborted)
                    {
                        runtime.CancelExecution(
                            RuntimeCancellationKind.DebuggingTimeout,
                            $"Debug runtime timeout reached ({maxRuntimeSeconds}s).");
                    }
                }
                catch (TaskCanceledException ex)
                {
                    FlowBloxLogManager.Instance.GetLogger().Error(
                        "The debug runtime timeout monitor was cancelled before completion.",
                        ex);
                }
            });
        }

        private static RuntimeExternalDebuggingInformation MapDebuggingInformation(RunnerExternalDebuggingInformation debugging)
        {
            if (debugging == null)
                return null;

            return new RuntimeExternalDebuggingInformation
            {
                MaxRuntimeSeconds = Math.Max(1, debugging.MaxRuntimeSeconds),
                TargetFlowBlockName = debugging.TargetFlowBlockName,
                IncludeTargetExecution = debugging.IncludeTargetExecution,
                MaxCapturedFieldValueChanges = Math.Max(0, debugging.MaxCapturedFieldValueChanges)
            };
        }

        private static void CollectOutputs(FlowBloxRuntime runtime, RunnerResponse response)
        {
            var outputs = runtime.GetAllOutputs();
            foreach (var outputKvp in outputs)
            {
                var list = new List<ProjectOutputDatasetDto>();

                foreach (var ds in outputKvp.Value)
                {
                    list.Add(new ProjectOutputDatasetDto
                    {
                        OutputName = ds.OutputName,
                        CreatedUtc = ds.CreatedUtc,
                        Values = ds.Values ?? new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase)
                    });
                }

                response.Outputs[outputKvp.Key] = list;
            }
        }

        private static void TryWriteDebuggingResult(
            FlowBloxRuntime runtime,
            RunnerExternalDebuggingInformation requestDebugging,
            RunnerResponse response)
        {
            if (requestDebugging == null)
                return;

            var debuggingResult = runtime.GetDebuggingResult();
            if (debuggingResult == null)
                return;

            var filePath = requestDebugging.DebuggingResultFilePath;
            if (string.IsNullOrWhiteSpace(filePath))
            {
                var fileName = $"debugging_{DateTime.UtcNow:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}.json";
                filePath = Path.Combine(Path.GetTempPath(), "FlowBloxRunner", fileName);
            }

            RunnerJson.WriteFile(filePath, debuggingResult);
            response.DebuggingResultFilePath = filePath;
        }

        private static void ApplyOptionOverrides(FlowBloxOptions flowBloxOptions, Dictionary<string, string> overrides)
        {
            if (overrides == null || overrides.Count == 0)
                return;

            foreach (var kvp in overrides)
            {
                var key = kvp.Key;
                var value = kvp.Value;

                var opt = flowBloxOptions.GetOption(key);
                if (opt == null)
                {
                    Report($"Option override ignored: '{key}' not found.", FlowBloxLogLevel.Warning);
                    continue;
                }

                opt.Value = value;
                Report($"Option '{key}' overridden with '{value}'.", FlowBloxLogLevel.Info);
            }
        }

        private static void ApplyUserFieldOverrides(Dictionary<string, string> userFields)
        {
            userFields ??= new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var fieldElement in FlowBloxRegistryProvider.GetRegistry().GetUserFields(UserFieldTypes.Input))
            {
                if (userFields.TryGetValue(fieldElement.Name, out var stringValue))
                {
                    fieldElement.StringValue = stringValue;
                    var displayValue = fieldElement.IsPassword
                        ? GlobalConstants.HiddenSensitiveValue
                        : stringValue;

                    Report($"User field '{fieldElement.Name}' set to '{displayValue}'.", FlowBloxLogLevel.Info);
                }
                else
                {
                    fieldElement.StringValue = null;
                    if (string.IsNullOrEmpty(fieldElement.StringValue))
                        Report($"No value provided for input field '{fieldElement.Name}'.", FlowBloxLogLevel.Warning);
                    else
                    {
                        var displayValue = fieldElement.IsPassword
                            ? GlobalConstants.HiddenSensitiveValue
                            : fieldElement.DefaultValue;
                        Report($"No value provided for input field '{fieldElement.Name}', using default value '{displayValue}'.", FlowBloxLogLevel.Info);
                    }
                }
            }
        }
    }
}

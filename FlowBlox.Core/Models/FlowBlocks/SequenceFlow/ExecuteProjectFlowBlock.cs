using FlowBlox.Core.Extensions;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Attributes.FlowBlox.Core.Attributes;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Enums;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow.ExecuteProject;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Models.Runtime.Debugging;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Collections.Specialized;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text.Json;
using static FlowBlox.Core.Util.RunnerHostResolver;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util.Projects;
using FlowBlox.Core.Util.Updates;
using FlowBlox.Core.Util.DeepCopier;
using JsonIgnore = Newtonsoft.Json.JsonIgnoreAttribute;
using FlowBlox.Core.Runner.Contracts;

namespace FlowBlox.Core.Models.FlowBlocks
{
    [FlowBloxUIGroup("ExecuteProjectFlowBlock_Groups_Project", 0)]
    [FlowBloxUIGroup("ExecuteProjectFlowBlock_Groups_Parameters", 1)]
    [Display(Name = "ExecuteProjectFlowBlock_DisplayName", Description = "ExecuteProjectFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
    public class ExecuteProjectFlowBlock : BaseSingleResultFlowBlock
    {
        private static readonly ConcurrentDictionary<string, Lazy<Task<string>>> ProjectNames = new(StringComparer.OrdinalIgnoreCase);
        private readonly object _projectCacheLock = new();
        private string _projectCacheKey;
        private ProjectMetadata _projectMetadataCache;
        private FlowBloxProject _projectDefinitionCache;
        private ObservableCollection<ExecuteProjectParameterMappingEntry> _parameterMappings;
        private string _projectSpaceGuid;
        private ProjectSpaceVersionSource? _versionSource;

        public ExecuteProjectFlowBlock()
        {
            ParameterMappings = new();
        }

        [ConditionallyRequired]
        [ActivationCondition(ActivationMethod = nameof(IsProjectFileVisible))]
        [Display(
            Name = "ExecuteProjectFlowBlock_ProjectFile",
            Description = "ExecuteProjectFlowBlock_ProjectFile_Description",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project",
            Order = 0)]
        [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.FL)]
        [FlowBloxUIFileSelection("FlowBlox project (*.fbprj)|*.fbprj|All files (*.*)|*.*")]
        public string ProjectFile { get; set; }

        [Display(
            Name = "ExecuteProjectFlowBlock_UseParentProjectDirectories",
            Description = "ExecuteProjectFlowBlock_UseParentProjectDirectories_Tooltip",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project")]
        public bool UseParentProjectDirectories { get; set; } = true;

        private bool IsProjectFileVisible() => string.IsNullOrWhiteSpace(ProjectSpaceGuid);

        [ConditionallyRequired]
        [ActivationCondition(ActivationMethod = nameof(IsProjectSpaceGuidVisible))]
        [Display(
            Name = "ExecuteProjectFlowBlock_ProjectSpaceGuid",
            Description = "ExecuteProjectFlowBlock_ProjectSpaceGuid_Description",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project",
            Order = 1)]
        public string ProjectSpaceGuid
        {
            get => _projectSpaceGuid;
            set
            {
                if (string.Equals(_projectSpaceGuid, value, StringComparison.Ordinal))
                    return;

                _projectSpaceGuid = value;
                OnPropertyChanged();
            }
        }

        private bool IsProjectSpaceGuidVisible() => string.IsNullOrWhiteSpace(ProjectFile);

        [JsonIgnore]
        [DeepCopierIgnore]
        [ActivationCondition(ActivationMethod = nameof(IsProjectSpaceGuidVisible))]
        [DependsOnProperty(MemberName = nameof(ProjectSpaceGuid))]
        [Display(
            Name = "ExecuteProjectFlowBlock_ProjectName",
            Description = "ExecuteProjectFlowBlock_ProjectName_Tooltip",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project",
            Order = -1)]
        [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
        public string ProjectName => GetProjectName();

        [ActivationCondition(ActivationMethod = nameof(IsProjectSpaceGuidVisible))]
        [Display(
            Name = "ExecuteProjectFlowBlock_ProjectSpaceVersionSource",
            Description = "ExecuteProjectFlowBlock_ProjectSpaceVersionSource_Tooltip",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project",
            Order = 2)]
        [FlowBloxUI(UISelectionButtons.None)]
        public ProjectSpaceVersionSource VersionSource
        {
            get => _versionSource ?? (ProjectSpaceVersion.HasValue || PropertySelectedFieldMap.ContainsKey(nameof(ProjectSpaceVersion))
                ? ProjectSpaceVersionSource.Manual
                : ProjectSpaceVersionSource.LatestStableOrWorking);
            set => _versionSource = value;
        }

        public bool ShouldSerializeVersionSource() => _versionSource.HasValue;

        internal ProjectSpaceVersionSource? ConfiguredVersionSource
        {
            get => _versionSource;
            set => _versionSource = value;
        }

        private bool IsManualVersionVisible() => IsProjectSpaceGuidVisible() && VersionSource == ProjectSpaceVersionSource.Manual;

        [ActivationCondition(ActivationMethod = nameof(IsManualVersionVisible))]
        [ConditionallyRequired]
        [Range(1, int.MaxValue)]
        [Display(
            Name = "ExecuteProjectFlowBlock_ProjectSpaceVersion",
            Description = "ExecuteProjectFlowBlock_ProjectSpaceVersion_Description",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project",
            Order = 3)]
        public int? ProjectSpaceVersion { get; set; }

        [Display(
            Name = "ExecuteProjectFlowBlock_AbortOnWarning",
            Description = "ExecuteProjectFlowBlock_AbortOnWarning_Description",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project",
            Order = 4)]
        [FlowBloxUI(UISelectionButtons.None)]
        public bool AbortOnWarning { get; set; } = false;

        [Display(
            Name = "ExecuteProjectFlowBlock_EnableAppNotifications",
            Description = "ExecuteProjectFlowBlock_EnableAppNotifications_Tooltip",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Project",
            Order = 5)]
        [FlowBloxUI(UISelectionButtons.None)]
        public bool EnableAppNotifications { get; set; } = false;

        [Display(
            Name = "ExecuteProjectFlowBlock_ParameterMappings",
            Description = "ExecuteProjectFlowBlock_ParameterMappings_Description",
            ResourceType = typeof(FlowBloxTexts),
            GroupName = "ExecuteProjectFlowBlock_Groups_Parameters",
            Order = 0)]
        [FlowBloxUI(DisplayLabel = false)]
        [FlowBloxDataGrid(IsMovable = true)]
        public ObservableCollection<ExecuteProjectParameterMappingEntry> ParameterMappings
        {
            get => _parameterMappings;
            set
            {
                if (_parameterMappings != null)
                    _parameterMappings.CollectionChanged -= ParameterMappingsChanged;
                _parameterMappings = value;
                if (_parameterMappings != null)
                    _parameterMappings.CollectionChanged += ParameterMappingsChanged;
                ParameterMappingsChanged(this, null);
            }
        }

        [JsonIgnore]
        [DeepCopierIgnore]
        [Display(Name = "ExecuteProjectFlowBlock_InputFields", Description = "ExecuteProjectFlowBlock_InputFields_Tooltip",
            ResourceType = typeof(FlowBloxTexts), GroupName = "ExecuteProjectFlowBlock_Groups_Parameters", Order = 1)]
        [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
        [FlowBloxDataGrid(ColumnMemberNames = [nameof(ProjectFieldMetadata.Name), nameof(ProjectFieldMetadata.FieldType),
            nameof(ProjectFieldMetadata.DefaultValue), nameof(ProjectFieldMetadata.IsPassword), nameof(ProjectFieldMetadata.IsRequiredAtRuntimeStartup)])]
        [FlowBloxAssociation(Operations = UIOperations.None)]
        public List<ProjectFieldMetadata> InputFields => GetInputFieldMetadata().ToList();

        private void ParameterMappingsChanged(object sender, NotifyCollectionChangedEventArgs args)
        {
            foreach (var entry in ParameterMappings ?? Enumerable.Empty<ExecuteProjectParameterMappingEntry>())
            {
                if (entry != null)
                    entry.Owner = this;
            }
        }

        public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(
            string.IsNullOrWhiteSpace(ProjectSpaceGuid) ? FlowBloxIcons.project : FlowBloxIcons.project_space, 16);
        public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(
            string.IsNullOrWhiteSpace(ProjectSpaceGuid) ? FlowBloxIcons.project : FlowBloxIcons.project_space, 32);

        public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;
        public override FlowBlockCategory GetCategory() => FlowBlockCategory.ControlFlow;

        public override void RuntimeStarted(BaseRuntime runtime)
        {
            base.RuntimeStarted(runtime);
            ClearProjectCache();
            string key = null;
            try
            {
                var target = ResolveTarget(runtime.Project);
                key = target.CacheKey;
                runtime.Report($"FlowBlock '{Name}': Preloading child project ({key}).");
                if (!string.IsNullOrWhiteSpace(target.Guid) && string.IsNullOrWhiteSpace(target.LocalWorkingFile))
                {
                    if (string.IsNullOrWhiteSpace(FlowBloxAccountManager.Instance.GetUserToken(target.Endpoint)))
                        new FlowBloxAutoLoginExecutor().TryAutoLoginAsync().GetAwaiter().GetResult();
                }

                if (GetReferencedProject(runtime.Project) == null)
                    throw new InvalidOperationException("No project could be loaded. Check the Project Space reference or local project file.");

                runtime.Report($"FlowBlock '{Name}': Child project preloaded successfully ({key}).");
            }
            catch (Exception exception)
            {
                var context = string.IsNullOrEmpty(key) ? string.Empty : $" ({key})";
                var message = $"FlowBlock '{Name}': Could not preload child project{context}. {exception.Message}";
                runtime.Report(message, FlowBloxLogLevel.Error, exception);
                throw new InvalidOperationException(message, exception);
            }
        }

        public override void RuntimeFinished(BaseRuntime runtime)
        {
            ClearProjectCache();
            base.RuntimeFinished(runtime);
        }

        private void ClearProjectCache()
        {
            lock (_projectCacheLock)
            {
                _projectCacheKey = null;
                _projectMetadataCache = null;
                _projectDefinitionCache = null;
            }
        }

        public override List<string> GetDisplayableProperties()
        {
            var properties = base.GetDisplayableProperties();
            properties.Add(nameof(ProjectName));
            properties.Add(nameof(ProjectFile));
            properties.Add(nameof(ProjectSpaceGuid));
            properties.Add(nameof(VersionSource));
            properties.Add(nameof(ProjectSpaceVersion));
            return properties;
        }

        private string GetProjectName()
        {
            var projectSpaceGuid = this.Resolve(block => block.ProjectSpaceGuid);
            if (string.IsNullOrWhiteSpace(projectSpaceGuid))
                return string.Empty;

            var fallback = FlowBloxResourceUtil.GetLocalizedString(
                "ExecuteProjectFlowBlock_ProjectNameUnavailable", typeof(FlowBloxTexts));
            if (!Guid.TryParse(projectSpaceGuid, out var guid))
                return fallback;

            var baseUrl = FlowBloxOptions.GetOptionInstance()
                .GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value;
            if (string.IsNullOrWhiteSpace(baseUrl))
                return fallback;
            var token = FlowBloxAccountManager.Instance.GetUserToken(baseUrl);
            var key = $"{baseUrl.TrimEnd('/')}|{guid:N}";
            var name = ProjectNames.GetOrAdd(key, _ => new Lazy<Task<string>>(
                () => Task.Run(() => LoadProjectNameAsync(baseUrl, guid.ToString("N"), token))));
            try
            {
                return name.Value.WaitAsync(TimeSpan.FromSeconds(GlobalConstants.RemotePropertyLoadTimeoutSeconds))
                    .GetAwaiter().GetResult() ?? fallback;
            }
            catch (TimeoutException)
            {
                return fallback;
            }
        }

        private static async Task<string> LoadProjectNameAsync(string baseUrl, string guid, string token)
        {
            try
            {
                using var timeout = new CancellationTokenSource(
                    TimeSpan.FromSeconds(GlobalConstants.RemotePropertyLoadTimeoutSeconds));
                var api = new FlowBloxWebApiService(baseUrl);
                var response = await api.GetProjectAsync(
                    new FbProjectRequest { Guid = guid },
                    token,
                    timeout.Token).ConfigureAwait(false);
                var projectName = response.Success ? response.ResultObject?.Name?.Trim() : null;
                return string.IsNullOrEmpty(projectName) ? null : projectName;
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Warn("Could not load Project Space project name.", exception);
                return null;
            }
        }

        public override bool Execute(BaseRuntime runtime, object data)
        {
            return this.Invoke(runtime, data, () =>
            {

                if (string.IsNullOrWhiteSpace(ProjectSpaceGuid) && string.IsNullOrWhiteSpace(ProjectFile))
                    throw new ValidationException("Either the project file or a Project Space GUID must be specified.");

                var cmd = RunnerHostResolver.Resolve();

                var workDir = CreateWorkingDirectory();
                var requestFile = Path.Combine(workDir, "request.json");
                var responseFile = Path.Combine(workDir, "response.json");

                var request = BuildRunnerRequest(runtime);

                var onnxMaster = FlowBlox.Core.Util.LocalAI.Master.OnnxInferenceClient.GetConnection(runtime);
                request.OnnxMasterEndpoint = onnxMaster.Endpoint;
                FlowBlox.Core.Runner.Serialization.RunnerJson.WriteProtectedRequestFile(requestFile, request);
                _ = StartRunnerHost(cmd, requestFile, responseFile, runtime, onnxMaster.AccessToken);

                if (!File.Exists(responseFile))
                    throw new InvalidOperationException($"RunnerHost did not create a response file: {responseFile}");

                var responseJson = File.ReadAllText(responseFile);
                if (string.IsNullOrWhiteSpace(responseJson))
                    throw new InvalidOperationException("Runner response file is empty.");

                var response = JsonSerializer.Deserialize<Runner.Contracts.RunnerResponse>(
                    responseJson,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (response == null)
                    throw new InvalidOperationException("Runner response could not be deserialized.");

                var projectContext = "Child project";
                if (!string.IsNullOrWhiteSpace(response.ProjectName))
                    projectContext += $" '{response.ProjectName}'";

                if (!string.IsNullOrWhiteSpace(response.LogfilePath))
                    runtime.Report($"{projectContext}: Runtime log file is located at: {response.LogfilePath}", FlowBloxLogLevel.Info);

                foreach (var failure in response.ExecutionEnvironmentPrerequisiteFailures ?? new())
                    runtime.NotifyExecutionEnvironmentPrerequisiteFailure(failure);

                foreach (var warning in (response.Warnings ?? new())
                    .Where(message => !string.IsNullOrWhiteSpace(message))
                    .Distinct(StringComparer.Ordinal))
                    runtime.Report($"{projectContext}: {warning}", FlowBloxLogLevel.Warning);

                if (!response.Success)
                {
                    ReportChildFailure(runtime, projectContext, response);
                    return;
                }

                GenerateResult(runtime, responseJson);
            });
        }

        internal static void ReportChildFailure(
            BaseRuntime runtime,
            string projectContext,
            Runner.Contracts.RunnerResponse response)
        {
            var failureMessage = !string.IsNullOrWhiteSpace(response.AbortMessage)
                ? response.AbortMessage
                : !string.IsNullOrWhiteSpace(response.ErrorMessage)
                    ? response.ErrorMessage
                    : $"Execution failed (ExitCode={response.ExitCode}).";

            // Keep the first abort message and its exception together, even when it has no exception.
            // Use the runner-level exception only when no abort diagnostic was recorded.
            var exceptionDetails = response.AbortException;
            
            if (string.IsNullOrWhiteSpace(response.AbortMessage) && string.IsNullOrWhiteSpace(exceptionDetails))
                exceptionDetails = response.Exception;

            ChildProjectExecutionException? exception = null;
            
            if (!string.IsNullOrWhiteSpace(exceptionDetails))
                exception = new ChildProjectExecutionException(failureMessage, exceptionDetails);

            // Attach the exception to the first error so each parent can forward it once.
            runtime.Report($"{projectContext}: {failureMessage}", FlowBloxLogLevel.Error, exception);

            // Log each distinct child error detail that the first report did not include.
            foreach (var error in new[] { response.ErrorMessage, response.AbortMessage, response.Exception, response.AbortException }
                .Where(message => !string.IsNullOrWhiteSpace(message))
                .Where(message => !string.Equals(message, failureMessage, StringComparison.Ordinal))
                .Where(message => !string.Equals(message, exceptionDetails, StringComparison.Ordinal))
                .Distinct(StringComparer.Ordinal))
                runtime.Report($"{projectContext}: {error}", FlowBloxLogLevel.Error);

            runtime.CancelExecution(RuntimeCancellationKind.Unknown, failureMessage);
        }

        private static string CreateWorkingDirectory()
        {
            var dir = Path.Combine(Path.GetTempPath(), "FlowBloxRunner", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private FlowBlox.Core.Runner.Contracts.RunnerRequest BuildRunnerRequest(BaseRuntime runtime)
        {
            var userFields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var optionOverrides = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in ParameterMappings ?? Enumerable.Empty<ExecuteProjectParameterMappingEntry>())
            {
                if (entry == null)
                    continue;

                if (string.IsNullOrWhiteSpace(entry.TargetKey))
                    throw new ValidationException("TargetKey must not be empty in parameter mappings.");

                if (string.IsNullOrWhiteSpace(entry.TargetValue))
                    throw new ValidationException($"TargetValue must not be empty in parameter mappings for '{entry.TargetKey}'.");

                var value = entry.Resolve(owner => owner.TargetValue);

                if (entry.TargetType == ExecuteProjectTargetType.UserField)
                    userFields[entry.TargetKey] = value;
                else
                    optionOverrides[entry.TargetKey] = value;
            }

            // Use the concrete version or file preloaded for this run.
            var child = GetReferencedProject(runtime.Project)
                ?? throw new InvalidOperationException("The child project could not be loaded.");
            
            var shareDirectories = this.Resolve(x => x.UseParentProjectDirectories);
            return new RunnerRequest
            {
                ParentInputDirectory = shareDirectories ? runtime.Project.ProjectInputDirectory : null,
                ParentOutputDirectory = shareDirectories ? runtime.Project.ProjectOutputDirectory : null,
                SessionGuid = runtime.Project.SessionGuid,
                ProjectFile = child.ProjectFilePath,
                ProjectSpaceGuid = string.IsNullOrWhiteSpace(child.ProjectFilePath) ? child.ProjectSpaceGuid : null,
                ProjectSpaceVersion = child.ProjectSpaceVersion,
                ProjectSpaceEndpoint = child.ProjectSpaceEndpointUri,
                ProjectSpaceCacheOnly = true,
                ProjectSpaceDependencyOverrides = new(runtime.Project.ProjectSpaceDependencyOverrides),

                AutoRestart = false, // hard requirement
                AbortOnWarning = AbortOnWarning,
                EnableAppNotifications = runtime.EnableAppNotifications && EnableAppNotifications,
                UserFields = userFields,
                PasswordFieldNames = child.UserFields?
                    .Where(field => field.IsPassword)
                    .Select(field => field.Name)
                    .ToList(),
                OptionOverrides = optionOverrides
            };
        }

        private static int StartRunnerHost(
            RunnerHostCommand runnerHostCommand,
            string requestFile,
            string responseFile,
            BaseRuntime runtime,
            string onnxMasterRegistration)
        {
            var psi = new ProcessStartInfo
            {
                FileName = runnerHostCommand.FileName,
                Arguments = runnerHostCommand.BuildArguments(requestFile, responseFile),
                UseShellExecute = false,
                CreateNoWindow = true
            };

            psi.Environment[Runner.Contracts.RunnerRequest.OnnxMasterRegistrationVariable] = onnxMasterRegistration;
            using var proc = Process.Start(psi)
                ?? throw new InvalidOperationException("The child RunnerHost could not be started.");
            using var cancellation = runtime.GetCancellationToken().Register(() => RequestRunnerShutdown(runtime, proc));
            proc.WaitForExit();
            return proc.ExitCode;
        }

        private static void RequestRunnerShutdown(BaseRuntime runtime, Process process)
        {
            try
            {
                if (!process.HasExited)
                    ApplicationShutdownListener.RequestAsync(process.Id).GetAwaiter().GetResult();
            }
            catch (Exception exception)
            {
                runtime.Report("Failed to request cooperative shutdown of the child RunnerHost.", FlowBloxLogLevel.Warning, exception);
            }
        }


        private IReadOnlyList<ProjectFieldMetadata> GetInputFieldMetadata()
        {
            try
            {
                return GetOrCacheProjectMetadata()?.InputFields ?? [];
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Could not load project input field suggestions.", ex);
                return [];
            }
        }

        public IEnumerable<string> GetInputFieldNames() => GetInputFieldMetadata()
            .Select(field => field.Name)
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase);

        public IEnumerable<string> GetOutputNames()
        {
            try
            {
                var project = GetOrCacheProjectMetadata();
                return project?.Outputs.Keys
                    .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                    .ToList() ?? [];
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("No output names could be extracted from the project.", ex);
                return [];
            }
        }

        public IEnumerable<string> GetOutputPropertyNames(string outputName)
        {
            if (string.IsNullOrWhiteSpace(outputName))
                return Enumerable.Empty<string>();

            try
            {
                var project = GetOrCacheProjectMetadata();
                return project != null && project.Outputs.TryGetValue(outputName, out var fields)
                    ? fields
                    : [];
            }
            catch
            {
                return Enumerable.Empty<string>();
            }
        }

        private ProjectMetadata GetOrCacheProjectMetadata()
        {
            return GetReferencedProject() == null ? null : _projectMetadataCache;
        }

        /// <summary>
        /// Returns the detached definition used by metadata and input-file inheritance.
        /// </summary>
        public FlowBloxProject GetReferencedProject() => GetReferencedProject(FlowBloxProjectManager.Instance.ActiveProject);

        internal FlowBloxProject GetReferencedProject(FlowBloxProject owner)
        {
            var target = ResolveTarget(owner);
            var cacheKey = target.CacheKey;
            if (string.IsNullOrWhiteSpace(cacheKey))
                return null;

            lock (_projectCacheLock)
            {
                if (string.Equals(_projectCacheKey, cacheKey, StringComparison.OrdinalIgnoreCase))
                    return _projectDefinitionCache;

                var loadedProject = LoadProject(target);
                if (loadedProject == null)
                    return null;

                var project = ProjectMetadataReader.Read(loadedProject);
                _projectCacheKey = cacheKey;
                _projectMetadataCache = project;
                _projectDefinitionCache = loadedProject;
                if (owner != null)
                    loadedProject.ProjectSpaceDependencyOverrides = owner.ProjectSpaceDependencyOverrides;
                return loadedProject;
            }
        }

        internal string BuildProjectCacheKey(FlowBloxProject owner) => ResolveTarget(owner).CacheKey;

        internal ExecuteProjectTarget ResolveTarget(FlowBloxProject owner)
        {
            var guid = this.Resolve(block => block.ProjectSpaceGuid);
            if (string.IsNullOrWhiteSpace(guid))
                return new ExecuteProjectTarget { File = this.Resolve(block => block.ProjectFile) };

            var endpoint = string.IsNullOrWhiteSpace(owner?.ProjectSpaceEndpointUri)
                ? FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiProjectServiceBaseUrl).Value
                : owner.ProjectSpaceEndpointUri;
            var temporary = Guid.TryParse(guid, out _)
                ? owner?.ProjectSpaceDependencyOverrides.GetValueOrDefault(ProjectSpaceDependencyOverride.Key(
                    endpoint, guid, owner.ProjectGuid, owner.ProjectSpaceVersion, Name))
                : null;
            var source = temporary?.Source ?? VersionSource;
            return new ExecuteProjectTarget
            {
                Guid = guid,
                Endpoint = endpoint,
                VersionSource = source,
                Version = source == ProjectSpaceVersionSource.Manual
                    ? temporary?.Version ?? this.Resolve(block => block.ProjectSpaceVersion)
                    : null,
                LocalWorkingFile = temporary?.ResolveLocalWorkingFile(endpoint, guid)
            };
        }

        private static FlowBloxProject LoadProject(ExecuteProjectTarget target)
        {
            if (!string.IsNullOrWhiteSpace(target.Guid))
            {
                if (!string.IsNullOrWhiteSpace(target.LocalWorkingFile))
                    return FlowBloxProject.FromFile(target.LocalWorkingFile);

                if (target.VersionSource == ProjectSpaceVersionSource.Manual && target.Version is not > 0)
                    throw new ValidationException("An explicit Project Space version must be a positive number.");

                var api = new FlowBloxWebApiService(target.Endpoint);
                var token = FlowBloxAccountManager.Instance.GetUserToken(target.Endpoint);
                return Task.Run(async () =>
                {
                    var version = target.VersionSource == ProjectSpaceVersionSource.LatestStableOrWorking
                        ? await ProjectSpaceVersionResolver.ResolveLatestAsync(target.Guid, token, api)
                        : target.Version;
                    return await FlowBloxProject.FromProjectSpaceGuidAsync(target.Guid, version, token, api);
                }).GetAwaiter().GetResult();
            }

            if (!string.IsNullOrWhiteSpace(target.File) && File.Exists(target.File))
                return FlowBloxProject.FromFile(target.File);

            return null;
        }
    }
}

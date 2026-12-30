namespace FlowBlox.Core.Constants
{
    /// <summary>
    /// Shared keys for accessing built-in application options.
    /// Registration sites retain literal keys so defaults remain easy to read.
    /// </summary>
    public static class OptionsConstants
    {
        public const string VaultValues = "Vault.Values";

        public const string AIApprovedSkillProjects = "AI.ApprovedSkillProjects";
        public const string AICompactTypeDescriptions = "AI.CompactTypeDescriptions";
        public const string AIAssistantConfiguration = "AI.AssistantConfiguration";
        public const string AIAssistantHistoryDirectory = "AI.AssistantHistoryDirectory";
        public const string AICommuncationProtocolDir = "AI.CommuncationProtocolDir";
        public const string AIOnnxGenAIModelRootDirectory = "AI.Onnx.GenAI.ModelRootDirectory";
        public const string AIOnnxProviderBenchmarkStatus = "AI.Onnx.ProviderBenchmarkStatus";
        public const string AIOnnxProvider = "AI.Onnx.Provider";
        public const string AIOnnxMaxResidentModels = "AI.Onnx.MaxResidentModels";
        public const string AIOnnxCpuPrefillChunkSize = "AI.Onnx.CpuPrefillChunkSize";
        public const string AIOnnxDirectMlPrefillChunkSize = "AI.Onnx.DirectMlPrefillChunkSize";
        public const string AIOnnxCudaPrefillChunkSize = "AI.Onnx.CudaPrefillChunkSize";
        public const string AIOnnxOpenVinoPrefillChunkSize = "AI.Onnx.OpenVinoPrefillChunkSize";
        public const string AIOnnxOpenVinoCacheEnabled = "AI.Onnx.OpenVinoCacheEnabled";
        public const string AIOnnxQAModelRootDirectory = "AI.Onnx.QA.ModelRootDirectory";

        public const string AccountLicenseToken = "Account.LicenseToken";
        public const string AccountLoginData = "Account.LoginData";

        public const string ApiExtensionServiceBaseUrl = "Api.ExtensionServiceBaseUrl";
        public const string ApiProjectServiceBaseUrl = "Api.ProjectServiceBaseUrl";
        public const string ApiSkillServiceBaseUrl = "Api.SkillServiceBaseUrl";

        public const string ProjectSpaceViewOwnOpenVersion = "UI.ProjectSpace.OpenVersion.MyProjects";
        public const string ProjectSpaceViewPublicOpenVersion = "UI.ProjectSpace.OpenVersion.PublicProjects";

        public const string AsposeWordsLicenseBase64 = "Aspose.Words.LicenseBase64";

        public const string CounterAlphanumericRange = "Counter.Alphanumeric.Range";

        public const string CsvTableCellSeparator = "CsvTable.CellSeparator";

        public const string EPPlusLicenseKeyOrName = "EPPlus.LicenseKeyOrName";
        public const string EPPlusLicenseType = "EPPlus.LicenseType";

        public const string EditorDefaultPath = "Editor.DefaultPath";

        public const string FieldViewMaxDisplayLength = "FieldView.MaxDisplayLength";
        public const string FieldViewShowFlowBlock = "FieldView.ShowFlowBlock";
        public const string FieldViewSingleLineFieldValues = "FieldView.SingleLineFieldValues";

        public const string GridDefaultSize = "Grid.DefaultSize";
        public const string GridResetNotificationsOnRuntimeFinish = "Grid.ResetNotificationsOnRuntimeFinish";

        public const string JoinFlowBlockDefaultSeparator = "JoinFlowBlock.DefaultSeparator";

        public const string MainPanelDockSettings = "MainPanel.DockSettings";

        public const string ModifierDefaultSeparator = "Modifier.DefaultSeparator";

        public const string NotificationsConfiguration = "Notifications.Configuration";
        public const string NotificationsSmtpPassword = "Notifications.SmtpPassword";

        public const string ParsingDateTimeFormat = "Parsing.DateTimeFormat";
        public const string ParsingDecimalSeparator = "Parsing.DecimalSeparator";
        public const string ParsingGroupSeparator = "Parsing.GroupSeparator";

        public const string PathsApplicationLogDir = "Paths.ApplicationLogDir";
        public const string PathsDeepCopierProtocolDir = "Paths.DeepCopierProtocolDir";
        public const string PathsDocumentsDir = "Paths.DocumentsDir";
        public const string PathsExtensionsDir = "Paths.ExtensionsDir";
        public const string PathsGlobalDataDir = "Paths.GlobalDataDir";
        public const string PathsInputDir = "Paths.InputDir";
        public const string PathsLocalAppDataDir = "Paths.LocalAppDataDir";
        public const string PathsOpenVinoCacheDir = "Paths.OpenVinoCacheDir";
        public const string PathsOutputDir = "Paths.OutputDir";
        public const string PathsProblemTraceDir = "Paths.ProblemTraceDir";
        public const string PathsProjectDir = "Paths.ProjectDir";
        public const string PathsRuntimeLogDir = "Paths.RuntimeLogDir";
        public const string PathsScheduledTasksDir = "Paths.ScheduledTasksDir";
        public const string PathsToolboxCacheDir = "Paths.ToolboxCacheDir";
        public const string PathsToolboxDir = "Paths.ToolboxDir";
        public const string PathsToolboxUserFile = "Paths.ToolboxUserFile";

        public const string PopUpAIPromptQuickStartCompleted = "PopUp.AIPrompt.QuickStartCompleted";
        public const string PopUpAiAssistantQuickStartCompleted = "PopUp.AiAssistant.QuickStartCompleted";
        public const string PopUpComponentValidationGuidanceCompleted = "PopUp.Component.ValidationGuidanceCompleted";
        public const string PopUpOnnxGenAIQuickStartCompleted = "PopUp.OnnxGenAI.QuickStartCompleted";
        public const string PopUpOnnxQAQuickStartCompleted = "PopUp.OnnxQA.QuickStartCompleted";
        public const string PopUpSequenceDetectionQuickStartCompleted = "PopUp.SequenceDetection.QuickStartCompleted";
        public const string PopUpWebBrowserQuickStartCompleted = "PopUp.WebBrowser.QuickStartCompleted";

        public const string PropertyWindowApplyButtonSelection = "PropertyWindow.ApplyButtonSelection";
        public const string PropertyWindowEnableApplySplitButton = "PropertyWindow.EnableApplySplitButton";
        public const string PropertyWindowEnableSaveSplitButton = "PropertyWindow.EnableSaveSplitButton";
        public const string PropertyWindowSaveButtonSelection = "PropertyWindow.SaveButtonSelection";

        public const string RuntimeAutoRestart = "Runtime.AutoRestart";
        public const string RuntimeAutoRestartCacheMode = "Runtime.AutoRestart.CacheMode";
        public const string RuntimeCacheMode = "Runtime.CacheMode";
        public const string RuntimeDebuggingStepTimeunit = "Runtime.Debugging.StepTimeunit";
        public const string RuntimeDebuggingStepwiseExecution = "Runtime.Debugging.StepwiseExecution";
        public const string RuntimeDebuggingStopOnWarning = "Runtime.Debugging.StopOnWarning";
        public const string RuntimeProblemTracingMaxFieldValueLength = "Runtime.ProblemTracing.MaxFieldValueLength";
        public const string RuntimeStepTimeunit = "Runtime.StepTimeunit";
        public const string RuntimeWindowLogAction = "Runtime.Window.LogAction";
        public const string RuntimeWindowLogStatus = "Runtime.Window.LogStatus";

        public const string SQLAllowDestructiveStatements = "SQL.AllowDestructiveStatements";
        public const string SQLAllowUpdateStatements = "SQL.AllowUpdateStatements";
        public const string PathsDistributedDataDirectory = "Paths.DistributedDataDirectory";
        public const string PathsSkillProjectDirectory = "Paths.SkillProjectDirectory";

        public const string SampleExtensionFlowBlockDefaultOutputText = "SampleExtensionFlowBlock.DefaultOutputText";

        public const string SplitFlowBlockDefaultSeparator = "SplitFlowBlock.DefaultSeparator";

        public const string TestDefinitionViewHideLastLayerNeighbours = "TestDefinitionView.HideLastLayerNeighbours";

        public const string UICulture = "UI.Culture";
        public const string UIStyle = "UI.Style";

        public const string UpdatesInstallerManifestUrl = "Updates.InstallerManifestUrl";
        public const string UpdatesInstallOnExit = "Updates.InstallOnExit";
        public const string UpdatesAutoDownload = "Updates.AutoDownload";

        public const string PopUpMediaDownloadQuickStartCompleted = "PopUp.MediaDownload.QuickStartCompleted";
        public const string PopUpFFmpegMediaDownloadQuickStartCompleted = "PopUp.FFmpegMediaDownload.QuickStartCompleted";
        public const string PopUpFFmpegToolQuickStartCompleted = "PopUp.FFmpegTool.QuickStartCompleted";

        public const string PopUpYtDlpQuickStartCompleted = "PopUp.YtDlp.QuickStartCompleted.V2";

        public const string WebBrowserServiceName = "WebBrowser.ServiceName";
        public const string WebServerConfirmOnApplicationExit = "WebServer.ConfirmOnApplicationExit";
        public const string WebServerConfiguration = "WebServer.Configuration";
        public const string ProjectsExcludedFolders = "Projects.ExcludedFolders";
        public const string ProjectsReadNotices = "Projects.ReadNotices";
        public const string WebBrowserServiceSettings = "WebBrowser.ServiceSettings";

        public const string WebRequestAccept = "WebRequest.Accept";
        public const string WebRequestAcceptEncoding = "WebRequest.AcceptEncoding";
        public const string WebRequestEncoding = "WebRequest.Encoding";
        public const string WebRequestExpectContinue = "WebRequest.ExpectContinue";
        public const string WebRequestKeepAlive = "WebRequest.KeepAlive";
        public const string WebRequestPostContentType = "WebRequest.PostContentType";
        public const string WebRequestTimeout = "WebRequest.Timeout";
        public const string WebRequestUserAgent = "WebRequest.UserAgent";
        public const string WebRequestVersion = "WebRequest.Version";
    }
}

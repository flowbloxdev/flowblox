using FlowBlox.Core.Util.LocalAI.Master;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.AI.TokenSelector;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.DeepCopier;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.DistributedData;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Provider.Toolbox;
using Microsoft.ML.OnnxRuntimeGenAI;
using GenAITokenizer = Microsoft.ML.OnnxRuntimeGenAI.Tokenizer;
using Newtonsoft.Json;
using SkiaSharp;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Text;

namespace FlowBlox.Core.Models.FlowBlocks.AI
{
    [FlowBloxUIGroup("OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", 10)]
    [Display(Name = "OnnxRuntimeGenAIFlowBlock_DisplayName", Description = "OnnxRuntimeGenAIFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
    [FlowBloxSpecialExplanation("OnnxGenAIFlowBlock_SpecialExplanation_ManagedResource", Icon = SpecialExplanationIcon.Information)]
    [FlowBloxSpecialExplanation("OnnxGenAIFlowBlock_SpecialExplanation_ModelProvisioning", Icon = SpecialExplanationIcon.Hint)]
    public class OnnxGenAIFlowBlock : OnnxModelFlowBlock
    {

        public const string DefaultModelFolderName = "Phi-4-mini-instruct-onnx";


        #region Tab: Default

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_ModelScript", Description = "OnnxRuntimeGenAIFlowBlock_ModelScript_Tooltip",
            ResourceType = typeof(FlowBloxTexts), Order = 0)]
        [FlowBloxComboBox]
        [FlowBloxItemsSource(Method = nameof(GetModelScripts))]
        [FlowBloxUI(UISelectionButtons.FLD)]
        [FlowBloxFieldSelection(AllowedFieldSelectionModes = FieldSelectionModes.Fields)]
        public string ModelScript { get; set; }

        public IEnumerable<string> GetModelScripts() => DistributedDataCatalog.GetPythonScriptNames();

        private bool UseManualSettings() => string.IsNullOrWhiteSpace(ModelScript);
        private bool UseManualTemplate() => UseManualSettings() && UseChatTemplate;

        public bool ShouldSerializeModelScript() => !UseManualSettings();
        public bool ShouldSerializeModelFolder() => UseManualSettings();
        public bool ShouldSerializeChatTemplate() => UseManualSettings();
        public bool ShouldSerializeUseChatTemplate() => UseManualSettings();

        [ActivationCondition(MemberName = nameof(ModelScript), ActivationMethod = nameof(UseManualSettings))]
        [ConditionallyRequired]
        [Display(Name = "OnnxRuntimeGenAIFlowBlock_ModelFolder", Description = "OnnxRuntimeGenAIFlowBlock_ModelFolder_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
        [FlowBloxFieldSelection(AllowedFieldSelectionModes = FieldSelectionModes.ProjectProperties)]
        [FlowBloxOpenFromFileSystem(InitialDirectoryMethod = nameof(GetInitialModelDirectory))]
        public override string ModelFolder { get; set; }

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_Prompt", ResourceType = typeof(FlowBloxTexts), Order = 2)]
        [FlowBloxTextBox(IsCodingMode = true, MultiLine = true)]
        [FlowBloxUI(ToolboxCategory = nameof(FlowBloxToolboxCategory.AIPromptTemplates))]
        [Required]
        public string Prompt { get; set; }

        #endregion

        #region Tab: Extended settings

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_AiExecutionProvider", Description = "OnnxRuntimeGenAIFlowBlock_AiExecutionProvider_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 0)]
        [JsonIgnore]
        [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
        public AiExecutionProviders AiExecutionProvider => OnnxExecutionProviderSettings.Current;

        internal AiExecutionProviders GetResolvedExecutionProvider() => AiExecutionProvider;

        public override void OnAfterLoad()
        {
            base.OnAfterLoad();
            PropertySelectedFieldMap.Remove(nameof(AiExecutionProvider));
        }

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_TokenSelectionStrategy", Description = "OnnxRuntimeGenAIFlowBlock_TokenSelectionStrategy_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        public TokenSelectionStrategy TokenSelectionStrategy { get; set; }

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_MaxNewTokens", Description = "OnnxRuntimeGenAIFlowBlock_MaxNewTokens_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings",
            ResourceType = typeof(FlowBloxTexts), Order = 2)]
        public int MaxNewTokens { get; set; }

        [Display(Name = "OnnxGenAIFlowBlock_PreloadModel", Description = "OnnxGenAIFlowBlock_PreloadModel_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 9)]
        public bool PreloadModel { get; set; }

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_Temperature", Description = "OnnxRuntimeGenAIFlowBlock_Temperature_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 3)]
        public float Temperature { get; set; }

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_TopP", Description = "OnnxRuntimeGenAIFlowBlock_TopP_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 4)]
        public float TopP { get; set; }

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_TopK", Description = "OnnxRuntimeGenAIFlowBlock_TopK_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 5)]
        public int TopK { get; set; }

        [ActivationCondition(MemberName = nameof(ModelScript), ActivationMethod = nameof(UseManualSettings))]
        [Display(Name = "OnnxRuntimeGenAIFlowBlock_UseChatTemplate", Description = "OnnxRuntimeGenAIFlowBlock_UseChatTemplate_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 6)]
        public bool UseChatTemplate { get; set; }

        [Display(Name = "OnnxRuntimeGenAIFlowBlock_SystemPrompt", Description = "OnnxRuntimeGenAIFlowBlock_SystemPrompt_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 7)]
        [FlowBloxTextBox(IsCodingMode = true, MultiLine = true)]
        [FlowBloxUI(ToolboxCategory = nameof(FlowBloxToolboxCategory.AIPromptTemplates))]
        public string SystemPrompt { get; set; }

        [ActivationCondition(MemberName = nameof(UseChatTemplate), ActivationMethod = nameof(UseManualTemplate))]
        [DependsOnProperty(MemberName = nameof(ModelScript))]
        [ConditionallyRequired]
        [Display(Name = "OnnxRuntimeGenAIFlowBlock_ChatTemplate", Description = "OnnxRuntimeGenAIFlowBlock_ChatTemplate_Tooltip",
            GroupName = "OnnxRuntimeGenAIFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 8)]
        [FlowBloxTextBox(IsCodingMode = true, MultiLine = true)]
        [FlowBloxUI(ToolboxCategory = nameof(FlowBloxToolboxCategory.ChatTemplates))]
        public string ChatTemplate { get; set; }

        #endregion

        public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_long, 16, SKColors.CadetBlue);
        public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.text_long, 32, SKColors.CadetBlue);
        public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;

        public OnnxGenAIFlowBlock()
        {
            ModelFolder = $"$Options::{OptionsConstants.AIOnnxGenAIModelRootDirectory}\\{DefaultModelFolderName}";
            MaxNewTokens = 200;

            Temperature = 0.0f;
            TopP = 1.0f;
            TopK = 1;

            UseChatTemplate = true;
            SystemPrompt = "You are a helpful assistant.";
            ChatTemplate = FlowBloxToolboxResourceProvider.GetToolboxElementContent(
                ToolboxConstants.ChatTemplatesCategory,
                ToolboxConstants.Phi4MiniInstructChatTemplateName);
        }

        public override void OptionsInit(List<OptionElement> defaults)
        {
            defaults.Add(new OptionElement(
                "AI.Onnx.GenAI.ModelRootDirectory",
                @"$Options::Paths.GlobalDataDir\onnx\genai",
                "User-specific root directory for ONNX Runtime GenAI models.",
                OptionElement.OptionType.Text,
                "ONNX GenAI: Model root directory",
                isPlaceholderEnabled: true));

            base.OptionsInit(defaults);
        }

        public override bool Execute(BaseRuntime runtime, object data)
        {
            return Invoke(runtime, data, () =>
            {

                var settings = ResolveModelSettings();
                var modelFolder = settings.ModelFolder;

                if (string.IsNullOrWhiteSpace(modelFolder) || !Directory.Exists(modelFolder))
                {
                    var failure = string.IsNullOrWhiteSpace(modelFolder)
                        ? null
                        : new ExecutionEnvironmentPrerequisiteException("ONNX GenAI", typeof(OnnxModelFlowBlock), modelFolder);
                    CreateNotification(runtime, OnnxRuntimeGenAiNotifications.ModelFolderMissing, failure);
                    GenerateResult(runtime);
                    return;
                }

                if (string.IsNullOrWhiteSpace(Prompt))
                {
                    CreateNotification(runtime, OnnxRuntimeGenAiNotifications.PromptMissing);
                    GenerateResult(runtime);
                    return;
                }

                string userPrompt = this.Resolve(owner => owner.Prompt);
                string systemPrompt = this.Resolve(owner => owner.SystemPrompt);

                string finalPrompt = settings.ChatTemplate == null
                    ? userPrompt
                    : ApplyChatTemplate(settings.ChatTemplate, systemPrompt, userPrompt);

                string result = null;
                var failed = false;
                try
                {
                    result = OnnxInferenceClient.Invoke(runtime, CreateRequest(OnnxOperation.Generate, modelFolder, finalPrompt)).Text;
                }
                catch (Exception ex) when (OnnxInferenceClient.ShouldHandleOperationFailure(ex))
                {
                    var isNativeFailure = ex is OnnxRuntimeGenAIException
                        || ex is OnnxRemoteException remote && remote.OriginalType == typeof(OnnxRuntimeGenAIException).FullName;
                    var notification = isNativeFailure
                        ? GetNativeFailureNotification(ex.Message)
                        : OnnxRuntimeGenAiNotifications.ExecutionFailed;
                    CreateNotification(runtime, notification, ex);
                    failed = true;
                }

                if (failed)
                {
                    GenerateResult(runtime);
                    return;
                }

                runtime.Report($"ONNX Runtime GenAI result: {result}");
                GenerateResult(runtime, result);
            });
        }

        internal static OnnxRuntimeGenAiNotifications GetNativeFailureNotification(string message)
        {
            // DirectML includes E_OUTOFMEMORY in its native message, even when the OS text is localized.
            if (message.Contains("8007000E", StringComparison.OrdinalIgnoreCase))
                return OnnxRuntimeGenAiNotifications.InsufficientMemory;

            var exceedsModelContext = message.Contains("max_length (", StringComparison.OrdinalIgnoreCase) &&
                message.Contains("cannot be greater than model context_length", StringComparison.OrdinalIgnoreCase);

            var exceedsSequenceLength =
                (message.Contains("input_ids size (", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("Input tokens size (", StringComparison.OrdinalIgnoreCase))
                && (message.Contains("exceeds max length (", StringComparison.OrdinalIgnoreCase)
                    || message.Contains("exceeds the max length (", StringComparison.OrdinalIgnoreCase));

            return exceedsModelContext || exceedsSequenceLength
                ? OnnxRuntimeGenAiNotifications.ContextWindowExceeded
                : OnnxRuntimeGenAiNotifications.ExecutionFailed;
        }

        private static string ApplyChatTemplate(string chatTemplate, string systemPrompt, string userPrompt)
        {

            return chatTemplate
                .Replace("{SystemPrompt}", systemPrompt ?? string.Empty)
                .Replace("{UserPrompt}", userPrompt ?? string.Empty);
        }

        public override void RuntimeStarted(BaseRuntime runtime)
        {
            base.RuntimeStarted(runtime);
            if (this.Resolve(block => block.PreloadModel))
                EnsureModelInitialized(runtime);
        }

        private OnnxInferenceRequest CreateRequest(OnnxOperation operation, string modelFolder, string prompt = "")
        {
            return new OnnxInferenceRequest
            {
                ModelKind = OnnxModelKind.GenAI,
                Operation = operation,
                Source = Name,
                Provider = AiExecutionProvider,
                ModelFolder = modelFolder,
                Prompt = prompt,
                Generation = operation == OnnxOperation.Load ? new OnnxGenerationOptions() : new OnnxGenerationOptions
                {
                    MaxNewTokens = this.Resolve(block => block.MaxNewTokens),
                    TokenSelectionStrategy = this.Resolve(block => block.TokenSelectionStrategy),
                    Temperature = this.Resolve(block => block.Temperature),
                    TopP = this.Resolve(block => block.TopP),
                    TopK = this.Resolve(block => block.TopK)
                }
            };
        }

        private void EnsureModelInitialized(BaseRuntime runtime)
        {
            OnnxAvailability.EnsureAvailable(this, runtime, OnnxRuntimeGenAiNotifications.PortableUnavailable);
            OnnxInferenceClient.Preload(runtime, this, CreateRequest(OnnxOperation.Load, ResolveModelSettings().ModelFolder), OnnxRuntimeGenAiNotifications.SetupRequired);
        }

        internal sealed class ModelSettings(string modelFolder, string chatTemplate)
        {
            public string ModelFolder { get; } = modelFolder;
            public string ChatTemplate { get; } = chatTemplate;
        }

        internal ModelSettings ResolveModelSettings()
        {
            if (!UseManualSettings())
            {
                var model = LocalAIScriptCatalog.RequireGenAI(this.Resolve(x => x.ModelScript));
                return new ModelSettings(FlowBloxFieldHelper.ReplaceFieldsInString(model.ModelFolder), model.ChatTemplate);
            }

            var folder = this.Resolve(x => x.ModelFolder);
            if (!this.Resolve(x => x.UseChatTemplate))
                return new ModelSettings(folder, null);

            var template = this.Resolve(x => x.ChatTemplate);
            if (string.IsNullOrEmpty(template))
                throw new ArgumentNullException(nameof(ChatTemplate));

            return new ModelSettings(folder, template);
        }

        private string GetInitialModelDirectory()
        {
            var directory = FlowBloxOptions.GetOptionInstance()
                .GetOption(OptionsConstants.AIOnnxGenAIModelRootDirectory)?.Value;
            return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory)
                ? directory
                : string.Empty;
        }

        public override List<string> GetDisplayableProperties()
        {
            var props = base.GetDisplayableProperties();
            props.Add(UseManualSettings() ? nameof(ModelFolder) : nameof(ModelScript));
            return props;
        }

        public override List<Type> NotificationTypes
        {
            get
            {
                var notificationTypes = base.NotificationTypes;
                notificationTypes.Add(typeof(OnnxRuntimeGenAiNotifications));
                return notificationTypes;
            }
        }
    }

    public enum OnnxRuntimeGenAiNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Model folder missing")]
        ModelFolderMissing,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Prompt is empty.")]
        PromptMissing,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Failed to execute prompt using ONNX Runtime GenAI.")]
        ExecutionFailed,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Setup required")]
        SetupRequired,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Context window exceeded")]
        ContextWindowExceeded,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "ONNX unavailable in portable")]
        PortableUnavailable,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "ONNX GenAI ran out of memory. Reduce the prompt or output token limit.")]
        InsufficientMemory
    }
}

using FlowBlox.Core.Util.LocalAI.Master;
using FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;
using Newtonsoft.Json;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.AI.OnnxQA;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;
using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.AI
{
    [FlowBloxUIGroup("OnnxQAFlowBlock_Groups_ExtendedSettings", 10)]
    [Display(Name = "OnnxQAFlowBlock_DisplayName", Description = "OnnxQAFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
    [FlowBloxSpecialExplanation("OnnxQAFlowBlock_SpecialExplanation_ModelFolder", Icon = SpecialExplanationIcon.Information)]
    [FlowBloxSpecialExplanation("OnnxQAFlowBlock_SpecialExplanation_ModelProvisioning", Icon = SpecialExplanationIcon.Hint)]
    [FlowBloxSpecialExplanation("OnnxQAFlowBlock_SpecialExplanation_Extractive", Icon = SpecialExplanationIcon.Hint)]
    public class OnnxQAFlowBlock : OnnxModelFlowBlock
    {
        public const string DefaultModelFolderName = "mdeberta-v3-base-squad2";


        #region Tab: Default

        [Required]
        [Display(Name = "OnnxQAFlowBlock_ModelFolder", Description = "OnnxQAFlowBlock_ModelFolder_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        [FlowBloxUI(UISelectionButtons.FLD | UISelectionButtons.DI)]
        [FlowBloxFieldSelection(AllowedFieldSelectionModes = FieldSelectionModes.ProjectProperties)]
        [FlowBloxOpenFromFileSystem(InitialDirectoryMethod = nameof(GetInitialModelDirectory))]
        public override string ModelFolder { get; set; }

        [Required]
        [Display(Name = "OnnxQAFlowBlock_Question", Description = "OnnxQAFlowBlock_Question_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 2)]
        [FlowBloxTextBox(MultiLine = false)]
        public string Question { get; set; }

        [Required]
        [Display(Name = "OnnxQAFlowBlock_Context", Description = "OnnxQAFlowBlock_Context_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 3)]
        [FlowBloxTextBox(MultiLine = true)]
        public string Context { get; set; }

        #endregion

        #region Tab: Extended settings

        [Display(Name = "OnnxQAFlowBlock_AiExecutionProvider", Description = "OnnxQAFlowBlock_AiExecutionProvider_Tooltip",
            GroupName = "OnnxQAFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 0)]
        [JsonIgnore]
        [FlowBloxUI(UISelectionButtons.None, ReadOnly = true)]
        public AiExecutionProviders AiExecutionProvider => OnnxExecutionProviderSettings.Current;

        internal AiExecutionProviders GetResolvedExecutionProvider() => AiExecutionProvider;

        public override void OnAfterLoad()
        {
            base.OnAfterLoad();
            PropertySelectedFieldMap.Remove(nameof(AiExecutionProvider));
        }

        [Range(16, 4096)]
        [Display(Name = "OnnxQAFlowBlock_MaxSequenceLength", Description = "OnnxQAFlowBlock_MaxSequenceLength_Tooltip",
            GroupName = "OnnxQAFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        public int MaxSequenceLength { get; set; }

        [Range(0, 4095)]
        [Display(Name = "OnnxQAFlowBlock_DocumentStride", Description = "OnnxQAFlowBlock_DocumentStride_Tooltip",
            GroupName = "OnnxQAFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 2)]
        public int DocumentStride { get; set; }

        [Range(1, 512)]
        [Display(Name = "OnnxQAFlowBlock_MaxAnswerLength", Description = "OnnxQAFlowBlock_MaxAnswerLength_Tooltip",
            GroupName = "OnnxQAFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 3)]
        public int MaxAnswerLength { get; set; }

        [Display(Name = "OnnxQAFlowBlock_AllowNoAnswer", Description = "OnnxQAFlowBlock_AllowNoAnswer_Tooltip",
            GroupName = "OnnxQAFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 4)]
        public bool AllowNoAnswer { get; set; }

        [ActivationCondition(MemberName = nameof(AllowNoAnswer), Value = true)]
        [Display(Name = "OnnxQAFlowBlock_NoAnswerThreshold", Description = "OnnxQAFlowBlock_NoAnswerThreshold_Tooltip",
            GroupName = "OnnxQAFlowBlock_Groups_ExtendedSettings", ResourceType = typeof(FlowBloxTexts), Order = 5)]
        public float NoAnswerThreshold { get; set; }

        #endregion

        public OnnxQAFlowBlock()
        {
            ModelFolder = $"$Options::{OptionsConstants.AIOnnxQAModelRootDirectory}\\{DefaultModelFolderName}";
            MaxSequenceLength = 384;
            DocumentStride = 128;
            MaxAnswerLength = 30;
            NoAnswerThreshold = 0.0f;
        }

        public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.comment_question, 16, SKColors.MediumVioletRed);
        public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.comment_question, 32, SKColors.MediumVioletRed);
        public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;
        public override FlowBlockCategory GetCategory() => FlowBlockCategory.AI;

        public override void OptionsInit(List<OptionElement> defaults)
        {
            defaults.Add(new OptionElement(
                "AI.Onnx.QA.ModelRootDirectory",
                @"$Options::Paths.GlobalDataDir\onnx\qa",
                "User-specific root directory for ONNX question-answering models.",
                OptionElement.OptionType.Text,
                "ONNX QA: Model root directory",
                isPlaceholderEnabled: true));

            base.OptionsInit(defaults);
        }

        public override void RuntimeStarted(BaseRuntime runtime)
        {
            base.RuntimeStarted(runtime);
            EnsureModelInitialized(runtime);
        }

        private OnnxInferenceRequest CreateRequest(OnnxOperation operation, string question = "", string context = "")
        {
            return new OnnxInferenceRequest
            {
                ModelKind = OnnxModelKind.QuestionAnswering,
                Operation = operation,
                Source = Name,
                Provider = AiExecutionProvider,
                ModelFolder = ResolveModelFolder(),
                Prompt = question,
                Text = context,
                QuestionAnswering = operation == OnnxOperation.Load ? new OnnxQuestionAnsweringOptions() : new OnnxQuestionAnsweringOptions
                {
                    MaxSequenceLength = this.Resolve(block => block.MaxSequenceLength),
                    DocumentStride = this.Resolve(block => block.DocumentStride),
                    MaxAnswerLength = this.Resolve(block => block.MaxAnswerLength),
                    AllowNoAnswer = this.Resolve(block => block.AllowNoAnswer),
                    NoAnswerThreshold = this.Resolve(block => block.NoAnswerThreshold)
                }
            };
        }

        private void EnsureModelInitialized(BaseRuntime runtime)
        {
            OnnxAvailability.EnsureAvailable(this, runtime, OnnxQANotifications.PortableUnavailable);
            OnnxInferenceClient.Preload(runtime, this, CreateRequest(OnnxOperation.Load), OnnxQANotifications.SetupRequired);
        }

        public override bool Execute(BaseRuntime runtime, object data)
        {
            return Invoke(runtime, data, () =>
            {

                var modelFolder = ResolveModelFolder();
                if (string.IsNullOrWhiteSpace(modelFolder) || !Directory.Exists(modelFolder))
                {
                    var failure = string.IsNullOrWhiteSpace(modelFolder)
                        ? null
                        : new ExecutionEnvironmentPrerequisiteException("ONNX QA", typeof(OnnxModelFlowBlock), modelFolder);
                    CreateNotification(runtime, OnnxQANotifications.ModelFolderMissing, failure);
                    GenerateResult(runtime);
                    return;
                }

                var question = this.Resolve(owner => owner.Question);
                var context = this.Resolve(owner => owner.Context);
                if (string.IsNullOrWhiteSpace(question) || string.IsNullOrWhiteSpace(context))
                {
                    CreateNotification(runtime, OnnxQANotifications.QuestionOrContextMissing);
                    GenerateResult(runtime);
                    return;
                }

                try
                {
                    var result = OnnxInferenceClient.Invoke(runtime, CreateRequest(OnnxOperation.Answer, question, context)).Text;
                    runtime.Report($"ONNX QA result: {result}");
                    GenerateResult(runtime, result);
                }
                catch (Exception ex) when (OnnxInferenceClient.ShouldHandleOperationFailure(ex))
                {
                    CreateNotification(runtime, OnnxQANotifications.ExecutionFailed, ex);
                    GenerateResult(runtime);
                }
            });
        }


        private string ResolveModelFolder() => this.Resolve(owner => owner.ModelFolder);

        private string GetInitialModelDirectory()
        {
            var directory = FlowBloxOptions.GetOptionInstance()
                .GetOption(OptionsConstants.AIOnnxQAModelRootDirectory)?.Value;
            return !string.IsNullOrWhiteSpace(directory) && Directory.Exists(directory)
                ? directory
                : string.Empty;
        }

        public override List<string> GetDisplayableProperties()
        {
            var properties = base.GetDisplayableProperties();
            properties.Add(nameof(ModelFolder));
            properties.Add(nameof(Question));
            return properties;
        }

        public override List<Type> NotificationTypes
        {
            get
            {
                var types = base.NotificationTypes;
                types.Add(typeof(OnnxQANotifications));
                return types;
            }
        }
    }

    public enum OnnxQANotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Model folder missing")]
        ModelFolderMissing,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Question or context is empty.")]
        QuestionOrContextMissing,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Failed to execute the ONNX question answering model.")]
        ExecutionFailed,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Setup required")]
        SetupRequired,

        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "ONNX unavailable in portable")]
        PortableUnavailable
    }
}

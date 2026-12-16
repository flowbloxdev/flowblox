using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Keeps bundled script metadata shared by the setup dialog and project configuration.
/// </summary>
public static class LocalAIScriptCatalog
{
    public static IReadOnlyList<LocalAIScriptMetadata> Scripts { get; } = Array.AsReadOnly(new[]
    {
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.Qwen3Instruct,
            ScriptName = "download_qwen3_instruct_onnx.py",
            ModelFolder = "$Project::InputDirectory/local-ai/qwen3",
            ChatTemplate = "<|im_start|>system\n{SystemPrompt}<|im_end|>\n<|im_start|>user\n{UserPrompt}<|im_end|>\n<|im_start|>assistant\n"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.Phi4Mini,
            ScriptName = "download_phi4_mini_instruct_onnx.py",
            ModelFolder = "$Project::InputDirectory/local-ai/phi4",
            ChatTemplate = "<|system|>{SystemPrompt}<|end|><|user|>{UserPrompt}<|end|><|assistant|>"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.Phi4,
            ScriptName = "download_phi4_onnx.py",
            ModelFolder = "$Project::InputDirectory/local-ai/phi4-14b",
            RecommendsGpu = true,
            ChatTemplate = "<|im_start|>system<|im_sep|>\n{SystemPrompt}<|im_end|>\n<|im_start|>user<|im_sep|>\n{UserPrompt}<|im_end|>\n<|im_start|>assistant<|im_sep|>\n"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.Qwen3LargeInstruct,
            ScriptName = "download_qwen3_14b_instruct_onnx.py",
            ModelFolder = "$Project::InputDirectory/local-ai/qwen3-14b",
            RecommendsGpu = true,
            ChatTemplate = "<|im_start|>system\n{SystemPrompt}<|im_end|>\n<|im_start|>user\n{UserPrompt}<|im_end|>\n<|im_start|>assistant\n<think>\n\n</think>\n\n"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.ExtractiveQA,
            FlowBlockType = typeof(OnnxQAFlowBlock),
            ScriptName = "export_onnx_qa_model.py",
            ModelFolder = $"$Options::{OptionsConstants.AIOnnxQAModelRootDirectory}/{OnnxQAFlowBlock.DefaultModelFolderName}",
            ModelRootDirectory = $"$Options::{OptionsConstants.AIOnnxQAModelRootDirectory}",
            UsesModelDirectoryLink = false
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.ContextCompression,
            FlowBlockType = typeof(OnnxContextCompressionFlowBlock),
            ScriptName = "download_knowledge_compression_model.py",
            ModelFolder = "$Project::InputDirectory/compression-model",
            ModelRootDirectory = "$Options::Paths.GlobalDataDir/onnx/compression"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.ContextSelectionBgeM3,
            FlowBlockType = typeof(OnnxContextSelectionFlowBlock),
            ScriptName = "download_bge_reranker_model.py",
            ModelFolder = "$Project::InputDirectory/context-selection-model",
            ModelRootDirectory = "$Options::Paths.GlobalDataDir/onnx/context-selection"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.ContextSelection,
            FlowBlockType = typeof(OnnxContextSelectionFlowBlock),
            ScriptName = "download_context_selection_model.py",
            ModelFolder = "$Project::InputDirectory/context-selection-model",
            ModelRootDirectory = "$Options::Paths.GlobalDataDir/onnx/context-selection"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.TextClassification,
            FlowBlockType = typeof(OnnxTextClassificationFlowBlock),
            ScriptName = "download_text_classification_model.py",
            ModelFolder = "$Project::InputDirectory/text-classification-model",
            ModelRootDirectory = "$Options::Paths.GlobalDataDir/onnx/text-classification"
        }
    });

    public static IEnumerable<LocalAIScriptMetadata> ForBlock(BaseFlowBlock block) =>
        Scripts.Where(script => Supports(script, block));

    public static bool Supports(LocalAIScriptMetadata script, BaseFlowBlock block) =>
        script.FlowBlockType.IsInstanceOfType(block);
}

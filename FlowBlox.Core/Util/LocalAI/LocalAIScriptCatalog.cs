using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Components.Knowledge.Embeddings;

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
            ScriptName = "download_qwen3_4b_instruct_2507_onnx.py",
            ModelFolder = "$Project::InputDirectory/local-ai/qwen3",
            ChatTemplate = "<|im_start|>system\n{SystemPrompt}<|im_end|>\n<|im_start|>user\n{UserPrompt}<|im_end|>\n<|im_start|>assistant\n"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.Qwen3EightB,
            ScriptName = "download_qwen3_8b_onnx.py",
            ModelFolder = "$Project::InputDirectory/local-ai/qwen3-8b",
            ChatTemplate = "<|im_start|>system\n{SystemPrompt}<|im_end|>\n<|im_start|>user\n{UserPrompt}<|im_end|>\n<|im_start|>assistant\n<think>\n\n</think>\n\n"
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
            ScriptName = "download_phi4_14b_onnx.py",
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
            ScriptName = "export_mdeberta_v3_base_squad2_onnx.py",
            ModelFolder = $"$Options::{OptionsConstants.AIOnnxQAModelRootDirectory}/{OnnxQAFlowBlock.DefaultModelFolderName}",
            ModelRootDirectory = $"$Options::{OptionsConstants.AIOnnxQAModelRootDirectory}",
            UsesModelDirectoryLink = false
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.ContextSelectionBgeM3,
            FlowBlockType = typeof(OnnxContextSelectionFlowBlock),
            ScriptName = "download_bge_reranker_v2_m3_onnx.py",
            ModelFolder = "$Project::InputDirectory/context-selection-model",
            ModelRootDirectory = "$Options::Paths.GlobalDataDir/onnx/context-selection"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.ContextSelection,
            FlowBlockType = typeof(OnnxContextSelectionFlowBlock),
            ScriptName = "download_mmarco_minilmv2_onnx.py",
            ModelFolder = "$Project::InputDirectory/context-selection-model",
            ModelRootDirectory = "$Options::Paths.GlobalDataDir/onnx/context-selection"
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.TextEmbedding,
            FlowBlockType = typeof(OnnxTextEmbeddingProvider),
            ScriptName = "download_paraphrase_multilingual_minilm_l12_v2_onnx.py",
            ModelFolder = "$Project::InputDirectory/embedding-model",
            ModelRootDirectory = null,
            UsesModelDirectoryLink = false
        },
        new LocalAIScriptMetadata
        {
            Model = LocalAIModel.TextClassification,
            FlowBlockType = typeof(OnnxTextClassificationFlowBlock),
            ScriptName = "download_multilingual_minilmv2_l6_nli_onnx.py",
            ModelFolder = "$Project::InputDirectory/text-classification-model",
            ModelRootDirectory = "$Options::Paths.GlobalDataDir/onnx/text-classification"
        }
    });

    internal static LocalAIScriptMetadata RequireGenAI(string scriptName) =>
        Scripts.SingleOrDefault(script => script.IsGenAI &&
            string.Equals(script.ScriptName, scriptName, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException(FlowBloxTexts.FlowBloxInputFile_InvalidGenAIScript);

    public static IEnumerable<LocalAIScriptMetadata> ForBlock(FlowBloxComponent block) =>
        Scripts.Where(script => Supports(script, block));

    public static bool Supports(LocalAIScriptMetadata script, FlowBloxComponent block) =>
        script.FlowBlockType.IsInstanceOfType(block);
}

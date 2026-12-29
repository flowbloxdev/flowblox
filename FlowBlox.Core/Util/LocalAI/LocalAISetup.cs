using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Components.Knowledge.Embeddings;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.DistributedData;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.Core.Util.LocalAI;

/// <summary>
/// Prepares and applies project and block configuration without downloading or executing a model.
/// </summary>
public sealed class LocalAISetup
{
    public const string GlobalProviderReference = "$Options::" + OptionsConstants.AIOnnxProvider;

    private readonly FlowBloxProject _project;
    private readonly FlowBloxComponent _block;
    private readonly LocalAIScriptMetadata _metadata;
    private readonly Func<string, bool> _scriptExists;
    private readonly LocalAISetupOptions _options;
    private FlowBloxInputFile _inputFile;
    private bool _prepared;

    public LocalAISetup(
        FlowBloxProject project,
        FlowBloxComponent block,
        LocalAIModel model,
        Func<string, bool> scriptExists = null,
        LocalAISetupOptions options = null)
    {
        _project = project;
        _block = block == null ? null : FlowBloxRegistryProvider.GetRegistry().Reload(block);
        _metadata = LocalAIScriptCatalog.Scripts.Single(script => script.Model == model);
        _scriptExists = scriptExists ?? (name => DistributedDataCatalog.ResolvePath(DistributedDataCatalog.PythonType, name) != null);
        _options = options ?? new LocalAISetupOptions();
    }

    public string ScriptName => _metadata.ScriptName;

    public string ModelFolder => _metadata.ModelFolder;

    public static bool CanConfigureBlock(FlowBloxProject project, FlowBloxComponent block)
    {
        if (project == null || block == null)
            return false;

        var registry = FlowBloxRegistryProvider.GetRegistry();
        var effectiveBlock = registry.Reload(block);
        var original = registry.GetOriginalRef(effectiveBlock);
        if (effectiveBlock is BaseFlowBlock flowBlock && original is BaseFlowBlock originalFlowBlock)
            return registry.GetFlowBlocks().Contains(flowBlock)
                && project.FlowBloxRegistry.GetFlowBlocks().Contains(originalFlowBlock);

        return effectiveBlock is OnnxTextEmbeddingProvider embedding
            && original is OnnxTextEmbeddingProvider originalEmbedding
            && registry.GetManagedObjects().Contains(embedding)
            && project.FlowBloxRegistry.GetManagedObjects().Contains(originalEmbedding);
    }

    public void Prepare()
    {
        _prepared = false;
        if (!CanConfigureBlock(_project, _block)
            || !LocalAIScriptCatalog.Supports(_metadata, _block))
            throw new InvalidOperationException(Text("LocalAISetup_IncompatibleBlock"));

        if (!_scriptExists(ScriptName))
            throw new InvalidOperationException(Text("LocalAISetup_MissingScript"));

        var modelFolder = _block is OnnxTextEmbeddingProvider embedding
            ? embedding.ModelFolder
            : ((OnnxModelFlowBlock)_block).ModelFolder;
        if (!_options.OverwriteBlockModel && !string.IsNullOrWhiteSpace(modelFolder))
            throw new InvalidOperationException(Text("LocalAISetup_BlockModelConflict"));
        var files = _project.InputFiles
            .Where(file => IsSetupScript(file.DistributedScriptFileName) || IsSetupScript(file.FileName))
            .ToList();
        if (files.Count > 1)
            throw new InvalidOperationException(Text("LocalAISetup_DuplicateScripts"));
        _inputFile = files.SingleOrDefault();

        if (_inputFile != null && !_options.OverwriteScript &&
            !InputFileMatches(BuildCommand(), allowEmbeddedScript: true))
            throw new InvalidOperationException(Text("LocalAISetup_ScriptConflict"));

        _prepared = true;
    }

    public bool ConfigureInputFile()
    {
        EnsurePrepared();
        var command = BuildCommand();
        var unchanged = InputFileMatches(command);
        if (_inputFile == null)
        {
            _inputFile = new FlowBloxInputFile { RelativePath = ScriptName };
            _project.InputFiles.Add(_inputFile);
        }
        _inputFile.DistributedScriptFileName = ScriptName;
        _inputFile.Command = command;
        _inputFile.ExecuteBeforeRuntime = true;
        _inputFile.SyncMode = FlowBloxInputFileSyncMode.AlwaysOverwrite;
        return unchanged;
    }

    private string BuildCommand() => BuildScriptCommand(_metadata);

    private bool IsSetupScript(string name) => string.Equals(
        DistributedDataCatalog.CanonicalPythonScriptName(name), ScriptName, StringComparison.OrdinalIgnoreCase);

    public static string BuildScriptCommand(LocalAIScriptMetadata metadata)
    {
        var command = $"python \"$InputFile::Path\" --provider \"{GlobalProviderReference}\"";
        if (metadata.ModelRootDirectory == null)
            return command + $" --output-directory \"{metadata.ModelFolder}\"";

        command += $" --model-root-directory \"{metadata.ModelRootDirectory}\"";
        if (metadata.UsesModelDirectoryLink)
            command += $" --model-directory-link \"{metadata.ModelFolder}\"";
        return command;
    }

    private bool InputFileMatches(string command, bool allowEmbeddedScript = false)
    {
        if (_inputFile == null || _inputFile.Command != command || !_inputFile.ExecuteBeforeRuntime ||
            _inputFile.SyncMode != FlowBloxInputFileSyncMode.AlwaysOverwrite)
            return false;

        if (_inputFile.IsDistributedScript)
            return IsSetupScript(_inputFile.DistributedScriptFileName);

        return allowEmbeddedScript && _inputFile.ContentBase64 != null &&
            _inputFile.ContentBytes.AsSpan().SequenceEqual(File.ReadAllBytes(DistributedDataCatalog.RequirePythonScript(ScriptName)));
    }

    public void ConfigureBlock() => ConfigureBlockModel();

    public void ConfigureBlockModel()
    {
        EnsurePrepared();
        _block.PropertySelectedFieldMap.Remove(nameof(OnnxGenAIFlowBlock.AiExecutionProvider));
        if (_block is OnnxTextEmbeddingProvider embedding)
            embedding.ModelFolder = ModelFolder;
        else
            ((OnnxModelFlowBlock)_block).ModelFolder = ModelFolder;
        if (_block is OnnxGenAIFlowBlock genAI)
        {
            if (!string.IsNullOrWhiteSpace(genAI.ModelScript))
                genAI.ModelScript = ScriptName;
            genAI.UseChatTemplate = true;
            genAI.ChatTemplate = _metadata.ChatTemplate;
        }
    }

    private void EnsurePrepared()
    {
        if (!_prepared)
            throw new InvalidOperationException(Text("LocalAISetup_NotPrepared"));
    }

    private static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(FlowBloxTexts));
}

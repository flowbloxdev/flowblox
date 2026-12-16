using System.Text;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.FlowBlocks.AI;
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
    private readonly BaseFlowBlock _block;
    private readonly LocalAIScriptMetadata _metadata;
    private readonly Func<string, string> _readScript;
    private readonly LocalAISetupOptions _options;
    private byte[] _script = [];
    private FlowBloxInputFile _inputFile;
    private bool _prepared;

    public LocalAISetup(
        FlowBloxProject project,
        BaseFlowBlock block,
        LocalAIModel model,
        Func<string, string> readScript = null,
        LocalAISetupOptions options = null)
    {
        _project = project;
        _block = block == null ? null : FlowBloxRegistryProvider.GetRegistry().Reload(block);
        _metadata = LocalAIScriptCatalog.Scripts.Single(script => script.Model == model);
        _readScript = readScript ?? (name => DistributedDataCatalog.ReadContent(DistributedDataCatalog.PythonType, name));
        _options = options ?? new LocalAISetupOptions();
    }

    public string ScriptName => _metadata.ScriptName;

    public string ModelFolder => _metadata.ModelFolder;

    public static bool CanConfigureBlock(FlowBloxProject project, BaseFlowBlock block)
    {
        if (project == null || block == null)
            return false;

        var registry = FlowBloxRegistryProvider.GetRegistry();
        var effectiveBlock = registry.Reload(block);
        var original = registry.GetOriginalRef(effectiveBlock) as BaseFlowBlock;
        return registry.GetFlowBlocks().Contains(effectiveBlock)
            && project.FlowBloxRegistry.GetFlowBlocks().Contains(original);
    }

    public void Prepare()
    {
        _prepared = false;
        if (!CanConfigureBlock(_project, _block)
            || !LocalAIScriptCatalog.Supports(_metadata, _block))
            throw new InvalidOperationException(Text("LocalAISetup_IncompatibleBlock"));

        var script = _readScript(ScriptName);
        if (string.IsNullOrWhiteSpace(script))
            throw new InvalidOperationException(Text("LocalAISetup_MissingScript"));
        _script = Encoding.UTF8.GetBytes(script.TrimStart('\uFEFF'));

        var modelFolder = _block switch
        {
            OnnxGenAIFlowBlock genAI => genAI.ModelFolder,
            OnnxQAFlowBlock qa => qa.ModelFolder,
            OnnxContextCompressionFlowBlock compression => compression.ModelFolder,
            OnnxContextSelectionFlowBlock selection => selection.ModelFolder,
            OnnxTextClassificationFlowBlock classification => classification.ModelFolder,
            _ => throw new InvalidOperationException(Text("LocalAISetup_IncompatibleBlock"))
        };
        if (!_options.OverwriteBlockModel && !string.IsNullOrWhiteSpace(modelFolder))
            throw new InvalidOperationException(Text("LocalAISetup_BlockModelConflict"));
        var files = _project.InputFiles
            .Where(file => string.Equals(file.FileName, ScriptName, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (files.Count > 1)
            throw new InvalidOperationException(Text("LocalAISetup_DuplicateScripts"));
        _inputFile = files.SingleOrDefault();

        if (_inputFile != null && !_options.OverwriteScript &&
            !InputFileMatches(BuildCommand()))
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
        _inputFile.ContentBytes = _script;
        _inputFile.Command = command;
        _inputFile.ExecuteBeforeRuntime = true;
        _inputFile.SyncMode = FlowBloxInputFileSyncMode.AlwaysOverwrite;
        return unchanged;
    }

    private string BuildCommand()
    {
        var command = $"python \"$InputFile::Path\" --provider \"{GlobalProviderReference}\"";
        command += $" --model-root-directory \"{_metadata.ModelRootDirectory}\"";
        if (_metadata.UsesModelDirectoryLink)
            command += $" --model-directory-link \"{ModelFolder}\"";
        return command;
    }

    private bool InputFileMatches(string command) => _inputFile != null
            && _inputFile.Command == command
            && _inputFile.ExecuteBeforeRuntime
            && _inputFile.SyncMode == FlowBloxInputFileSyncMode.AlwaysOverwrite
            && _inputFile.ContentBytes.SequenceEqual(_script);

    public void ConfigureBlock() => ConfigureBlockModel();

    public void ConfigureBlockModel()
    {
        EnsurePrepared();
        _block.PropertySelectedFieldMap.Remove(nameof(OnnxGenAIFlowBlock.AiExecutionProvider));
        if (_block is OnnxGenAIFlowBlock genAI)
        {
            genAI.ModelFolder = ModelFolder;
            genAI.UseChatTemplate = true;
            genAI.ChatTemplate = _metadata.ChatTemplate;
        }
        else if (_block is OnnxQAFlowBlock qa)
        {
            qa.ModelFolder = ModelFolder;
        }
        else if (_block is OnnxContextSelectionFlowBlock selection)
        {
            selection.ModelFolder = ModelFolder;
        }
        else if (_block is OnnxContextCompressionFlowBlock compression)
        {
            compression.ModelFolder = ModelFolder;
        }
        else if (_block is OnnxTextClassificationFlowBlock classification)
        {
            classification.ModelFolder = ModelFolder;
        }
    }

    private void EnsurePrepared()
    {
        if (!_prepared)
            throw new InvalidOperationException(Text("LocalAISetup_NotPrepared"));
    }

    private static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(FlowBloxTexts));
}

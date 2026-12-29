using FlowBlox.Core.Constants;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Util.Json;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.Reflection;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Components.Knowledge.Embeddings;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Util.DistributedData;

namespace FlowBloxTest.LocalAI;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class LocalAISetupTests
{
    private string _previousProvider = string.Empty;
    private bool _previousPlaceholderEnabled;

    [TestInitialize]
    public void InitializeProvider()
    {
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxProvider);
        _previousProvider = option.PersistentValue;
        _previousPlaceholderEnabled = option.IsPlaceholderEnabled;
        option.PersistentValue = "Default";
        option.IsPlaceholderEnabled = true;
    }

    [TestCleanup]
    public void RestoreProvider()
    {
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxProvider);
        option.PersistentValue = _previousProvider;
        option.IsPlaceholderEnabled = _previousPlaceholderEnabled;
    }

    [TestMethod]
    public void ModelScriptSwitchesFolderAndTemplateTogetherAndRestoresManualModeWhenCleared()
    {
        var block = new OnnxGenAIFlowBlock { ModelFolder = "custom", ChatTemplate = "manual", UseChatTemplate = false };
        bool IsActive(string property) => typeof(OnnxGenAIFlowBlock).GetProperty(property)!
            .GetCustomAttribute<ActivationConditionAttribute>()!.IsActive(block);

        Assert.IsNull(block.ModelScript);
        Assert.IsTrue(IsActive(nameof(block.ModelFolder)));
        Assert.IsFalse(IsActive(nameof(block.ChatTemplate)));
        var manualWithoutTemplate = block.ResolveModelSettings();
        Assert.AreEqual("custom", manualWithoutTemplate.ModelFolder);
        Assert.IsNull(manualWithoutTemplate.ChatTemplate);

        foreach (var model in LocalAIScriptCatalog.Scripts.Where(item => item.IsGenAI))
        {
            block.ModelScript = model.ScriptName;
            Assert.IsFalse(IsActive(nameof(block.ModelFolder)));
            Assert.IsFalse(IsActive(nameof(block.UseChatTemplate)));
            Assert.IsFalse(IsActive(nameof(block.ChatTemplate)));
            var settings = block.ResolveModelSettings();
            Assert.AreEqual(FlowBloxFieldHelper.ReplaceFieldsInString(model.ModelFolder), settings.ModelFolder);
            Assert.AreEqual(model.ChatTemplate, settings.ChatTemplate);
            var saved = JObject.Parse(JsonConvert.SerializeObject(block, JsonSettings.ProjectExport()));
            Assert.AreEqual(model.ScriptName, (string)saved[nameof(block.ModelScript)]);
            Assert.IsNull(saved[nameof(block.ModelFolder)]);
            Assert.IsNull(saved[nameof(block.ChatTemplate)]);
        }

        block.ModelScript = "unknown.py";
        Assert.ThrowsExactly<InvalidOperationException>(() => block.ResolveModelSettings());
        block.ModelScript = null;
        block.UseChatTemplate = true;
        Assert.IsTrue(IsActive(nameof(block.ModelFolder)));
        Assert.IsTrue(IsActive(nameof(block.ChatTemplate)));
        var manualWithTemplate = block.ResolveModelSettings();
        Assert.AreEqual("custom", manualWithTemplate.ModelFolder);
        Assert.AreEqual("manual", manualWithTemplate.ChatTemplate);
    }

    [TestMethod]
    [DataRow(LocalAIModel.Qwen3Instruct)]
    [DataRow(LocalAIModel.Phi4Mini)]
    [DataRow(LocalAIModel.Phi4)]
    [DataRow(LocalAIModel.Qwen3LargeInstruct)]
    [DataRow(LocalAIModel.ExtractiveQA)]
    [DataRow(LocalAIModel.ContextSelection)]
    [DataRow(LocalAIModel.ContextSelectionBgeM3)]
    [DataRow(LocalAIModel.TextClassification)]
    [DataRow(LocalAIModel.TextEmbedding)]
    public void PortableProject_FollowsGlobalProviderWithoutCreatingInputs(LocalAIModel model)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        FlowBloxComponent block = model switch
        {
            LocalAIModel.ExtractiveQA => new OnnxQAFlowBlock(),
            LocalAIModel.ContextSelection or LocalAIModel.ContextSelectionBgeM3 => new OnnxContextSelectionFlowBlock(),
            LocalAIModel.TextClassification => new OnnxTextClassificationFlowBlock(),
            LocalAIModel.TextEmbedding => new OnnxTextEmbeddingProvider(),
            _ => new OnnxGenAIFlowBlock()
        };
        if (block is OnnxTextEmbeddingProvider embedding)
            project.FlowBloxRegistry.RegisterManagedObject(embedding);
        else
            project.FlowBloxRegistry.RegisterFlowBlock((BaseFlowBlock)block);
        var setup = Configure(project, block, model);
        var file = project.InputFiles.Single();
        Assert.AreEqual(setup.ScriptName, file.DistributedScriptFileName);
        Assert.IsNull(file.ContentBase64);
        var source = DistributedDataCatalog.ResolvePath(DistributedDataCatalog.PythonType, setup.ScriptName);
        Assert.IsNotNull(source);
        CollectionAssert.AreEqual(File.ReadAllBytes(source), file.ContentBytes);
        Assert.IsEmpty(project.FlowBloxRegistry.GetUserFields().ToList());
        Assert.IsFalse(block.PropertySelectedFieldMap.ContainsKey(nameof(OnnxGenAIFlowBlock.AiExecutionProvider)));
        if (block is OnnxTextEmbeddingProvider)
            StringAssert.Contains(file.Command, $"--output-directory \"{setup.ModelFolder}\"");
        foreach (var provider in Enum.GetValues<AiExecutionProviders>())
        {
            FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxProvider).PersistentValue = provider.ToString();
            StringAssert.Contains(FlowBloxFieldHelper.ReplaceFieldsInString(file.Command), $"--provider \"{provider}\"");
            var actualProvider = block switch
            {
                OnnxGenAIFlowBlock genAI => genAI.AiExecutionProvider,
                OnnxQAFlowBlock qa => qa.AiExecutionProvider,
                OnnxContextSelectionFlowBlock selection => selection.AiExecutionProvider,
                OnnxTextClassificationFlowBlock classification => classification.AiExecutionProvider,
                OnnxTextEmbeddingProvider embeddingProvider => embeddingProvider.AiExecutionProvider,
                _ => throw new AssertFailedException("Unexpected block type.")
            };
            Assert.AreEqual(provider, actualProvider);
        }
    }

    [TestMethod]
    public void RepeatedSetup_ReusesScriptAcrossBlocksAndKeepsUserPrompts()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var first = new OnnxGenAIFlowBlock { Prompt = "User prompt", SystemPrompt = "System prompt" };
        var second = new OnnxGenAIFlowBlock();
        project.FlowBloxRegistry.RegisterFlowBlock(first);
        project.FlowBloxRegistry.RegisterFlowBlock(second);
        Configure(project, first, LocalAIModel.Qwen3Instruct);
        var setup = Configure(project, second, LocalAIModel.Qwen3Instruct);
        Assert.HasCount(1, project.InputFiles);
        Assert.IsTrue(setup.ConfigureInputFile());
        Assert.IsEmpty(project.FlowBloxRegistry.GetUserFields().ToList());
        Assert.AreEqual("User prompt", first.Prompt);
        Assert.AreEqual("System prompt", first.SystemPrompt);
    }

    [TestMethod]
    public void LegacyProviderMapping_IsRemovedWithoutChangingUnrelatedInput()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new OnnxGenAIFlowBlock();
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var legacy = new FieldElement(FieldTypes.Text)
        {
            Name = "OnnxProvider",
            UserField = true,
            UserFieldType = UserFieldTypes.Input,
            DefaultValue = "CUDA"
        };
        project.FlowBloxRegistry.RegisterManagedObject(legacy);
        block.PropertySelectedFieldMap[nameof(block.AiExecutionProvider)] = legacy.FullyQualifiedName;
        Configure(project, block, LocalAIModel.Phi4Mini);
        Assert.AreEqual("CUDA", legacy.DefaultValue);
        Assert.AreEqual(AiExecutionProviders.CPU, block.AiExecutionProvider);
        Assert.IsFalse(block.PropertySelectedFieldMap.ContainsKey(nameof(block.AiExecutionProvider)));
        StringAssert.Contains(project.InputFiles.Single().Command, "--provider \"$Options::AI.Onnx.Provider\"");
    }

    [TestMethod]
    public void MissingScript_PreventsPartialSetup()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new OnnxQAFlowBlock();
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var setup = new LocalAISetup(project, block, LocalAIModel.ExtractiveQA, _ => false);
        Assert.ThrowsExactly<InvalidOperationException>(() => setup.Prepare());
        Assert.ThrowsExactly<InvalidOperationException>(() => setup.ConfigureInputFile());
        Assert.IsEmpty(project.InputFiles);
        Assert.IsEmpty(project.FlowBloxRegistry.GetUserFields().ToList());
    }

    [TestMethod]
    public void QASetup_RejectsGenerativePresetBeforeChangingProject()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new OnnxQAFlowBlock();
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var setup = new LocalAISetup(project, block, LocalAIModel.Phi4Mini);
        Assert.ThrowsExactly<InvalidOperationException>(() => setup.Prepare());
        Assert.IsEmpty(project.InputFiles);
    }

    [TestMethod]
    public void Setup_ConvertsAnUnmodifiedEmbeddedScriptToAReference()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new OnnxGenAIFlowBlock();
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var setup = Configure(project, block, LocalAIModel.Qwen3Instruct);
        var inputFile = project.InputFiles.Single();
        inputFile.ContentBytes = inputFile.ContentBytes;
        Assert.IsFalse(inputFile.IsDistributedScript);

        setup.Prepare();

        Assert.IsFalse(setup.ConfigureInputFile());
        Assert.AreEqual(setup.ScriptName, inputFile.DistributedScriptFileName);
        Assert.HasCount(1, project.InputFiles);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void ConflictingScript_RequiresExplicitOverwrite(bool overwrite)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new OnnxGenAIFlowBlock { ModelFolder = "Before" };
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var file = new FlowBloxInputFile { RelativePath = "download_qwen3_instruct_onnx.py", Command = "custom command", ContentBase64 = "Y3VzdG9t" };
        project.InputFiles.Add(file);
        var setup = new LocalAISetup(project, block, LocalAIModel.Qwen3Instruct, options: new LocalAISetupOptions { OverwriteScript = overwrite });
        if (!overwrite)
        {
            Assert.ThrowsExactly<InvalidOperationException>(() => setup.Prepare());
            Assert.AreEqual("custom command", file.Command);
            Assert.AreEqual("Before", block.ModelFolder);
            return;
        }
        setup.Prepare();
        setup.ConfigureInputFile();
        setup.ConfigureBlock();
        Assert.AreSame(file, project.InputFiles.Single());
        Assert.AreEqual(setup.ScriptName, file.DistributedScriptFileName);
        Assert.AreEqual("download_qwen3_instruct_onnx.py", file.RelativePath);
        Assert.IsNull(file.ContentBase64);
        Assert.AreEqual(FlowBloxInputFileSyncMode.AlwaysOverwrite, file.SyncMode);
        StringAssert.Contains(file.Command, "--provider \"$Options::AI.Onnx.Provider\"");
    }

    [TestMethod]
    public void ExistingModel_RequiresOverwriteBeforeGlobalScriptChanges()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new OnnxGenAIFlowBlock { ModelFolder = "selected-model" };
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var setup = new LocalAISetup(project, block, LocalAIModel.Qwen3Instruct, options: new LocalAISetupOptions { OverwriteBlockModel = false });
        Assert.ThrowsExactly<InvalidOperationException>(() => setup.Prepare());
        Assert.IsEmpty(project.InputFiles);
        Assert.AreEqual("selected-model", block.ModelFolder);
    }

    private static LocalAISetup Configure(FlowBloxProject project, FlowBloxComponent block, LocalAIModel model)
    {
        var setup = new LocalAISetup(project, block, model);
        setup.Prepare();
        setup.ConfigureInputFile();
        setup.ConfigureBlock();
        return setup;
    }

}

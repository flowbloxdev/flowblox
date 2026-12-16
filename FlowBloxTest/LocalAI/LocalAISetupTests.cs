using System.Text;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.LocalAI;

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
    [DataRow(LocalAIModel.Qwen3Instruct)]
    [DataRow(LocalAIModel.Phi4Mini)]
    [DataRow(LocalAIModel.Phi4)]
    [DataRow(LocalAIModel.Qwen3LargeInstruct)]
    [DataRow(LocalAIModel.ExtractiveQA)]
    [DataRow(LocalAIModel.ContextCompression)]
    [DataRow(LocalAIModel.ContextSelection)]
    [DataRow(LocalAIModel.ContextSelectionBgeM3)]
    [DataRow(LocalAIModel.TextClassification)]
    public void PortableProject_FollowsGlobalProviderWithoutCreatingInputs(LocalAIModel model)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        BaseFlowBlock block = model switch
        {
            LocalAIModel.ExtractiveQA => new OnnxQAFlowBlock(),
            LocalAIModel.ContextCompression => new OnnxContextCompressionFlowBlock(),
            LocalAIModel.ContextSelection or LocalAIModel.ContextSelectionBgeM3 => new OnnxContextSelectionFlowBlock(),
            LocalAIModel.TextClassification => new OnnxTextClassificationFlowBlock(),
            _ => new OnnxGenAIFlowBlock()
        };
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var setup = Configure(project, block, model, ReadDistributedScript);
        var file = project.InputFiles.Single();
        Assert.AreEqual(ReadDistributedScript(setup.ScriptName).TrimStart('\uFEFF'), Encoding.UTF8.GetString(file.ContentBytes));
        Assert.IsEmpty(project.FlowBloxRegistry.GetUserFields().ToList());
        Assert.IsFalse(block.PropertySelectedFieldMap.ContainsKey(nameof(OnnxGenAIFlowBlock.AiExecutionProvider)));
        foreach (var provider in Enum.GetValues<AiExecutionProviders>())
        {
            FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxProvider).PersistentValue = provider.ToString();
            StringAssert.Contains(FlowBloxFieldHelper.ReplaceFieldsInString(file.Command), $"--provider \"{provider}\"");
            var actualProvider = block switch
            {
                OnnxGenAIFlowBlock genAI => genAI.AiExecutionProvider,
                OnnxQAFlowBlock qa => qa.AiExecutionProvider,
                OnnxContextCompressionFlowBlock compression => compression.AiExecutionProvider,
                OnnxContextSelectionFlowBlock selection => selection.AiExecutionProvider,
                OnnxTextClassificationFlowBlock classification => classification.AiExecutionProvider,
                _ => throw new AssertFailedException("Unexpected block type.")
            };
            Assert.AreEqual(provider, actualProvider);
        }
    }

    [TestMethod]
    public void CompressionSetup_ReusesBootstrapAndKeepsEvidenceSettingsAcrossBlocks()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var first = new OnnxContextCompressionFlowBlock
        {
            Context = "Source text",
            TargetCharacters = 6000
        };
        var second = new OnnxContextCompressionFlowBlock();
        project.FlowBloxRegistry.RegisterFlowBlock(first);
        project.FlowBloxRegistry.RegisterFlowBlock(second);

        Configure(project, first, LocalAIModel.ContextCompression, ReadDistributedScript);
        var setup = Configure(project, second, LocalAIModel.ContextCompression, ReadDistributedScript);

        Assert.HasCount(1, project.InputFiles);
        Assert.IsTrue(setup.ConfigureInputFile());
        StringAssert.Contains(project.InputFiles.Single().Command, "--model-root-directory \"$Options::Paths.GlobalDataDir/onnx/compression\"");
        StringAssert.Contains(project.InputFiles.Single().Command, $"--model-directory-link \"{first.ModelFolder}\"");
        Assert.AreEqual("Source text", first.Context);
        Assert.AreEqual(6000, first.TargetCharacters);
    }

    [TestMethod]
    public void CompressionSetup_RejectsQAPresetBeforeChangingProject()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new OnnxContextCompressionFlowBlock { ModelFolder = "selected-compressor" };
        project.FlowBloxRegistry.RegisterFlowBlock(block);
        var setup = new LocalAISetup(project, block, LocalAIModel.ExtractiveQA, _ => "script");

        Assert.ThrowsExactly<InvalidOperationException>(() => setup.Prepare());
        Assert.IsEmpty(project.InputFiles);
        Assert.AreEqual("selected-compressor", block.ModelFolder);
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
        Assert.AreEqual(AiExecutionProviders.Default, block.AiExecutionProvider);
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
        var setup = new LocalAISetup(project, block, LocalAIModel.ExtractiveQA, _ => " ");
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
        var setup = new LocalAISetup(project, block, LocalAIModel.Phi4Mini, _ => "script");
        Assert.ThrowsExactly<InvalidOperationException>(() => setup.Prepare());
        Assert.IsEmpty(project.InputFiles);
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
        var file = new FlowBloxInputFile { RelativePath = "download_qwen3_instruct_onnx.py", Command = "custom command", ContentBytes = Encoding.UTF8.GetBytes("custom script") };
        project.InputFiles.Add(file);
        var setup = new LocalAISetup(project, block, LocalAIModel.Qwen3Instruct, _ => "bundled script", new LocalAISetupOptions { OverwriteScript = overwrite });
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
        Assert.AreEqual("bundled script", Encoding.UTF8.GetString(file.ContentBytes));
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
        var setup = new LocalAISetup(project, block, LocalAIModel.Qwen3Instruct, _ => "script", new LocalAISetupOptions { OverwriteBlockModel = false });
        Assert.ThrowsExactly<InvalidOperationException>(() => setup.Prepare());
        Assert.IsEmpty(project.InputFiles);
        Assert.AreEqual("selected-model", block.ModelFolder);
    }

    private static LocalAISetup Configure(FlowBloxProject project, BaseFlowBlock block, LocalAIModel model, Func<string, string>? script = null)
    {
        var setup = new LocalAISetup(project, block, model, script ?? (_ => "bundled script"));
        setup.Prepare();
        setup.ConfigureInputFile();
        setup.ConfigureBlock();
        return setup;
    }

    private static string ReadDistributedScript(string name)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        {
            var path = Path.Combine(directory.FullName, "FlowBlox.Build", "data", "python", name);
            if (File.Exists(path))
                return File.ReadAllText(path);
        }
        throw new FileNotFoundException("Distributed Python script not found.", name);
    }
}

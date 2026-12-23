using FlowBlox.Core.Constants;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Components.Knowledge.Embeddings;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.LocalAI;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class GlobalOnnxProviderTests
{
    private bool _previousPlaceholderEnabled;
    private string _previousProvider = string.Empty;

    [TestInitialize]
    public void SaveOption()
    {
        _previousProvider = ProviderOption.PersistentValue;
        _previousPlaceholderEnabled = ProviderOption.IsPlaceholderEnabled;
        ProviderOption.IsPlaceholderEnabled = true;
    }

    [TestCleanup]
    public void RestoreOption()
    {
        ProviderOption.PersistentValue = _previousProvider;
        ProviderOption.IsPlaceholderEnabled = _previousPlaceholderEnabled;
    }

    [TestMethod]
    [DataRow(typeof(OnnxGenAIFlowBlock))]
    [DataRow(typeof(OnnxQAFlowBlock))]
    [DataRow(typeof(OnnxTextEmbeddingProvider))]
    public void LegacyCpuOverrideAndFieldSelection_CannotShadowGlobalOptionAcrossReload(Type type)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var oldInput = new FieldElement(FieldTypes.Text)
        {
            Name = "LegacyProvider",
            UserField = true,
            UserFieldType = UserFieldTypes.Input,
            DefaultValue = "Default"
        };
        project.FlowBloxRegistry.RegisterManagedObject(oldInput);
        const string legacy = "{\"AiExecutionProvider\":\"Default\",\"PropertySelectedFieldMap\":{\"AiExecutionProvider\":\"$User::LegacyProvider\"}}";
        ProviderOption.PersistentValue = "CUDA";
        var component = (FlowBloxComponent)JsonConvert.DeserializeObject(legacy, type)!;
        component.OnAfterLoad();
        Assert.IsFalse(component.PropertySelectedFieldMap.ContainsKey("AiExecutionProvider"));
        Assert.AreEqual(AiExecutionProviders.CUDA, GetProvider(component));

        var exported = JsonConvert.SerializeObject(component);
        Assert.IsNull(JObject.Parse(exported)["AiExecutionProvider"]);
        ProviderOption.PersistentValue = "DirectML";
        var reloaded = (FlowBloxComponent)JsonConvert.DeserializeObject(exported, type)!;
        reloaded.OnAfterLoad();
        oldInput.StringValue = "OpenVINO";
        Assert.AreEqual(AiExecutionProviders.DirectML, GetProvider(reloaded));
        Assert.AreEqual(AiExecutionProviders.DirectML, GetProvider(component));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("not-a-provider")]
    [DataRow("999")]
    public void InvalidGlobalValue_LeavesExecutionUnconfigured(string value)
    {
        ProviderOption.PersistentValue = value;
        Assert.IsNull(FlowBlox.Core.Util.LocalAI.OnnxExecutionProviderSettings.Configured);
        Assert.AreEqual("python model.py --provider \"\"", FlowBloxFieldHelper.ReplaceFieldsInString("python model.py --provider \"$Options::AI.Onnx.Provider\""));
        Assert.AreEqual(AiExecutionProviders.CPU, new OnnxGenAIFlowBlock().GetResolvedExecutionProvider());
        Assert.AreEqual(AiExecutionProviders.CPU, new OnnxQAFlowBlock().GetResolvedExecutionProvider());
        Assert.AreEqual(AiExecutionProviders.CPU, new OnnxTextEmbeddingProvider().AiExecutionProvider);
    }

    [TestMethod]
    public void LegacyDefaultOption_ResolvesToCpuWithoutReplacingTheStoredValue()
    {
        ProviderOption.PersistentValue = "Default";

        Assert.AreEqual("CPU", ProviderOption.Value);
        Assert.AreEqual("Default", ProviderOption.PersistentValue);
        Assert.AreEqual(AiExecutionProviders.CPU, GetProvider(new OnnxGenAIFlowBlock()));
    }

    [TestMethod]
    public void LegacyProviderInitialization_LeavesBenchmarkPendingAndKeepsProvider()
    {
        const string legacyName = "AI.Onnx.ProviderInitialized";
        const string benchmarkName = OptionsConstants.AIOnnxProviderBenchmarkStatus;
        var options = FlowBloxOptions.GetOptionInstance();
        var previousBenchmark = options.GetOption(benchmarkName);
        var previousLegacy = options.GetOption(legacyName);

        try
        {
            options.OptionCollection.Remove(benchmarkName);
            options.OptionCollection[legacyName] = new OptionElement(
                legacyName, bool.TrueString, string.Empty, OptionElement.OptionType.Boolean);
            ProviderOption.PersistentValue = "DirectML";

            options.InitDefaults(false);

            Assert.IsFalse(options.HasOption(legacyName));
            Assert.AreEqual(string.Empty, options.GetOption(benchmarkName).Value);
            Assert.AreEqual("DirectML", ProviderOption.Value);
        }
        finally
        {
            if (previousBenchmark != null)
                options.OptionCollection[benchmarkName] = previousBenchmark;
            else
                options.OptionCollection.Remove(benchmarkName);

            if (previousLegacy != null)
                options.OptionCollection[legacyName] = previousLegacy;
        }
    }

    private static OptionElement ProviderOption =>
        FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxProvider);

    private static AiExecutionProviders GetProvider(object component) => component switch
    {
        OnnxGenAIFlowBlock genAI => genAI.GetResolvedExecutionProvider(),
        OnnxQAFlowBlock qa => qa.GetResolvedExecutionProvider(),
        OnnxTextEmbeddingProvider embedding => embedding.AiExecutionProvider,
        _ => throw new ArgumentOutOfRangeException(nameof(component))
    };
}

using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util;

namespace FlowBloxTest.FlowBlocks.AI;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
[DoNotParallelize]
public sealed class OnnxResidencyOptionTests
{
    private string? _previousMaxResidentModels;

    [TestInitialize]
    public void InitializeOptions()
    {
        var options = FlowBloxOptions.GetOptionInstance();
        options.InitDefaults(false);
        var option = options.GetOption(OptionsConstants.AIOnnxMaxResidentModels);
        _previousMaxResidentModels = option.Value;
        option.Value = "1";
    }

    [TestCleanup]
    public void RestoreOptions()
    {
        FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.AIOnnxMaxResidentModels).Value = _previousMaxResidentModels;
    }

    [TestMethod]
    [DataRow("false", "1")]
    [DataRow("true", "0")]
    public void LegacyResidencyOptionMigratesWithoutLosingItsMeaning(string legacy, string expected)
    {
        var options = FlowBloxOptions.GetOptionInstance();
        options.OptionCollection.Remove(OptionsConstants.AIOnnxMaxResidentModels);
        options.OptionCollection["AI.Onnx.AllowMultipleLoadedModels"] = new OptionElement(
            "AI.Onnx.AllowMultipleLoadedModels", legacy, "Legacy residency.", OptionElement.OptionType.Boolean);
        try
        {
            options.InitDefaults(false);
            Assert.AreEqual(expected, options.GetOption(OptionsConstants.AIOnnxMaxResidentModels).Value);
            Assert.IsFalse(options.HasOption("AI.Onnx.AllowMultipleLoadedModels"));
        }
        finally
        {
            options.OptionCollection.Remove("AI.Onnx.AllowMultipleLoadedModels");
            options.InitDefaults(false);
        }
    }

    [TestMethod]
    public void ExplicitResidencyLimitWinsOverLegacyBoolean()
    {
        var options = FlowBloxOptions.GetOptionInstance();
        options.GetOption(OptionsConstants.AIOnnxMaxResidentModels).Value = "3";
        options.OptionCollection["AI.Onnx.AllowMultipleLoadedModels"] = new OptionElement(
            "AI.Onnx.AllowMultipleLoadedModels", "true", "Legacy residency.", OptionElement.OptionType.Boolean);
        try
        {
            options.InitDefaults(false);
            Assert.AreEqual("3", options.GetOption(OptionsConstants.AIOnnxMaxResidentModels).Value);
            Assert.IsFalse(options.HasOption("AI.Onnx.AllowMultipleLoadedModels"));
        }
        finally
        {
            options.OptionCollection.Remove("AI.Onnx.AllowMultipleLoadedModels");
        }
    }

}

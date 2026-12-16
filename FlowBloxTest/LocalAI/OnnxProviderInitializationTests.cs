using System.Xml;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Util.LocalAI;
using NSubstitute;

namespace FlowBloxTest.LocalAI;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class OnnxProviderInitializationTests
{
    [TestMethod]
    [DataRow(true, false, AiExecutionProviders.CUDA)]
    [DataRow(true, true, AiExecutionProviders.CUDA)]
    [DataRow(false, true, AiExecutionProviders.OpenVINO)]
    [DataRow(false, false, AiExecutionProviders.Default)]
    public void Detection_PrefersCudaThenOpenVinoWithCpuFallback(bool cuda, bool openVino, AiExecutionProviders expected)
    {
        var hardware = Substitute.For<IOnnxHardwareProbe>();
        hardware.SupportsCuda().Returns(cuda);
        hardware.SupportsOpenVino().Returns(openVino);

        var detector = new OnnxProviderDetector(hardware);

        Assert.AreEqual(expected, detector.Detect());
    }

    [TestMethod]
    [DataRow(AiExecutionProviders.CUDA)]
    [DataRow(AiExecutionProviders.OpenVINO)]
    [DataRow(AiExecutionProviders.Default)]
    public void Initialization_PersistsSelectionAndMarkerAcrossSerializedReload(AiExecutionProviders detectedProvider)
    {
        var detector = Substitute.For<IOnnxProviderDetector>();
        detector.Detect().Returns(detectedProvider);
        var defaults = CreateDefaults();
        var registration = new OnnxProviderOptionsRegistration(detector);
        registration.OptionsInit(defaults, []);
        Assert.AreEqual(detectedProvider.ToString(), defaults[0].PersistentValue);
        Assert.AreEqual(bool.TrueString, defaults[1].PersistentValue);

        var document = new XmlDocument();
        var reloaded = defaults
            .Select(option => OptionElement.FromXml(option.SaveXml(document)))
            .ToList();
        // A later explicit CPU selection must survive subsequent application starts.
        reloaded[0].PersistentValue = "Default";
        new OnnxProviderOptionsRegistration(detector).OptionsInit(CreateDefaults(), reloaded);

        Assert.AreEqual("Default", reloaded[0].PersistentValue);
        detector.Received(1).Detect();
    }

    [TestMethod]
    [DataRow("CUDA")]
    [DataRow("DirectML")]
    [DataRow("OpenVINO")]
    public void Initialization_RetainsExistingManualSelection(string selected)
    {
        var detector = Substitute.For<IOnnxProviderDetector>();
        var current = CreateDefaults();
        current[0].PersistentValue = selected;

        new OnnxProviderOptionsRegistration(detector).OptionsInit(CreateDefaults(), current);

        Assert.AreEqual(selected, current[0].PersistentValue);
        Assert.AreEqual(bool.TrueString, current[1].PersistentValue);
        detector.DidNotReceive().Detect();
    }

    [TestMethod]
    public void Initialization_FailedProbeUsesCpuAndDoesNotRetry()
    {
        var detector = Substitute.For<IOnnxProviderDetector>();
        detector.Detect().Returns(_ => throw new InvalidOperationException("Simulated driver failure"));
        var current = CreateDefaults();
        var registration = new OnnxProviderOptionsRegistration(detector);

        registration.OptionsInit(CreateDefaults(), current);
        new OnnxProviderOptionsRegistration(detector).OptionsInit(CreateDefaults(), current);

        Assert.AreEqual("Default", current[0].PersistentValue);
        Assert.AreEqual(bool.TrueString, current[1].PersistentValue);
        detector.Received(1).Detect();
    }

    private static List<OptionElement> CreateDefaults() =>
    [
        new OptionElement(OptionsConstants.AIOnnxProvider, "Default", "Provider", OptionElement.OptionType.Text),
        new OptionElement(OptionsConstants.AIOnnxProviderInitialized, "False", "Initialized", OptionElement.OptionType.Boolean)
    ];
}

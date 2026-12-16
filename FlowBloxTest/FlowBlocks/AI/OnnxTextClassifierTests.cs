using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Models.FlowBlocks.AI;
using Newtonsoft.Json;

namespace FlowBloxTest.FlowBlocks.AI;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class OnnxTextClassifierTests
{
    [TestMethod]
    [DataRow(AiExecutionProviders.Default, "model_int8.onnx")]
    [DataRow(AiExecutionProviders.CUDA, "model.onnx")]
    [DataRow(AiExecutionProviders.DirectML, "model.onnx")]
    [DataRow(AiExecutionProviders.OpenVINO, "model.onnx")]
    public void ProviderSwitchSelectsCompatibleWeightsWhenBothVariantsAreCached(
        AiExecutionProviders provider,
        string expectedFile)
    {
        var folder = Path.Combine(Path.GetTempPath(), "FlowBlox-Classification-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "onnx"));
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "onnx", "model_int8.onnx"), []);
            File.WriteAllBytes(Path.Combine(folder, "onnx", "model.onnx"), []);

            Assert.AreEqual(
                Path.Combine(folder, "onnx", expectedFile),
                OnnxTextClassifier.ResolveModelPath(folder, provider));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void GpuProviderRejectsCachedCpuWeightsWhenPortableGraphIsMissing()
    {
        var folder = Path.Combine(Path.GetTempPath(), "FlowBlox-Classification-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "onnx"));
        try
        {
            File.WriteAllBytes(Path.Combine(folder, "onnx", "model_int8.onnx"), []);
            Assert.ThrowsExactly<FileNotFoundException>(() =>
                OnnxTextClassifier.ResolveModelPath(folder, AiExecutionProviders.DirectML));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [TestMethod]
    public void ReadsEntailmentIndexFromModelInsteadOfAssumingLabelOrder()
    {
        Assert.AreEqual(2, OnnxTextClassifier.ReadEntailmentIndex(
            """{"id2label":{"0":"contradiction","1":"neutral","2":"entailment"}}"""));
        Assert.ThrowsExactly<InvalidDataException>(() => OnnxTextClassifier.ReadEntailmentIndex(
            """{"id2label":{"0":"LABEL_0","1":"LABEL_1"}}"""));
    }

    [TestMethod]
    public void SelectsConfiguredLabelWithGreatestEntailmentWithoutExponentialOverflow()
    {
        var categories = OnnxTextClassifier.ParseCategories(
            """{"first":"This is the first category.","second":"This is the second category."}""");

        Assert.AreEqual("second", OnnxTextClassifier.ChooseLabel(categories, [10000f, 10001f]));
        Assert.AreEqual("first", OnnxTextClassifier.ChooseLabel(categories, [-10000f, -10000f]));
    }

    [TestMethod]
    public void RejectsMissingOrNonFiniteModelScoresInsteadOfChoosingAnArbitraryCategory()
    {
        var categories = OnnxTextClassifier.ParseCategories("""{"a":"First.","b":"Second."}""");

        Assert.ThrowsExactly<InvalidDataException>(() => OnnxTextClassifier.ChooseLabel(categories, [float.NaN, 1f]));
        Assert.ThrowsExactly<InvalidDataException>(() => OnnxTextClassifier.ChooseLabel(categories, [1f, float.PositiveInfinity]));
        Assert.ThrowsExactly<InvalidDataException>(() => OnnxTextClassifier.ChooseLabel(categories, [1f]));
    }

    [TestMethod]
    public void RejectsAmbiguousCategoryMappingsBeforeInference()
    {
        Assert.ThrowsExactly<JsonReaderException>(() => OnnxTextClassifier.ParseCategories("""{"a":"First.","a":"Second."}"""));
        Assert.ThrowsExactly<InvalidDataException>(() => OnnxTextClassifier.ParseCategories("""{"a":"First."}"""));
        Assert.ThrowsExactly<InvalidDataException>(() => OnnxTextClassifier.ParseCategories("""{"a":"First.","b":true}"""));
        Assert.ThrowsExactly<InvalidDataException>(() => OnnxTextClassifier.ParseCategories("""{"a":"First.","b":" "}"""));
    }
}

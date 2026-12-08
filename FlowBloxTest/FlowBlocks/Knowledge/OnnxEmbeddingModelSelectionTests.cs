using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Util.Knowledge;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class OnnxEmbeddingModelSelectionTests
{
    private string _directory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FlowBloxEmbeddingVariants", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(_directory, "onnx"));
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, true);

    [TestMethod]
    public void SwitchingProvidersSelectsTheirOwnCachedExportWithoutChangingTheOther()
    {
        var cpu = Path.Combine(_directory, "onnx", "model_quint8_avx2.onnx");
        var gpu = Path.Combine(_directory, "onnx", "model.onnx");
        File.WriteAllText(cpu, "CPU quantized export");
        File.WriteAllText(gpu, "Portable FP32 export");

        Assert.AreEqual(cpu, OnnxEmbeddingModel.ResolveModelPath(_directory, AiExecutionProviders.Default));
        Assert.AreEqual(gpu, OnnxEmbeddingModel.ResolveModelPath(_directory, AiExecutionProviders.CUDA));
        Assert.AreEqual(gpu, OnnxEmbeddingModel.ResolveModelPath(_directory, AiExecutionProviders.DirectML));
        Assert.AreEqual(cpu, OnnxEmbeddingModel.ResolveModelPath(_directory, AiExecutionProviders.Default));
        Assert.AreEqual("CPU quantized export", File.ReadAllText(cpu));
        Assert.AreEqual("Portable FP32 export", File.ReadAllText(gpu));
    }

    [TestMethod]
    [DataRow(AiExecutionProviders.CUDA)]
    [DataRow(AiExecutionProviders.DirectML)]
    [DataRow(AiExecutionProviders.OpenVINO)]
    public void GpuProviderRejectsCpuOnlyCacheAndReportsTheMissingPortableExport(AiExecutionProviders provider)
    {
        File.WriteAllText(Path.Combine(_directory, "onnx", "model_quint8_avx2.onnx"), "Existing CPU export");
        var exception = Assert.ThrowsExactly<FileNotFoundException>(() => OnnxEmbeddingModel.ResolveModelPath(_directory, provider));
        Assert.AreEqual(Path.Combine(_directory, "onnx", "model.onnx"), exception.FileName);
    }

    [TestMethod]
    public void IncompleteGpuDownloadDoesNotFallBackToTheCpuExport()
    {
        File.WriteAllText(Path.Combine(_directory, "onnx", "model_quint8_avx2.onnx"), "Existing CPU export");
        File.WriteAllBytes(Path.Combine(_directory, "onnx", "model.onnx"), []);

        Assert.ThrowsExactly<FileNotFoundException>(() => OnnxEmbeddingModel.ResolveModelPath(_directory, AiExecutionProviders.DirectML));
    }

    [TestMethod]
    [DataRow(AiExecutionProviders.Default)]
    [DataRow(AiExecutionProviders.CUDA)]
    [DataRow(AiExecutionProviders.DirectML)]
    public void ExistingCustomPortableModelRemainsUsable(AiExecutionProviders provider)
    {
        var model = Path.Combine(_directory, "model.onnx");
        File.WriteAllText(model, "Custom portable model");

        Assert.AreEqual(model, OnnxEmbeddingModel.ResolveModelPath(_directory, provider));
    }
}

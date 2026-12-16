using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Util.Knowledge;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class KnowledgeEvidenceCompressionTests
{
    [TestMethod]
    public void CompressionUsesOnlyModelImportanceAndReturnsOriginalLinesInOrder()
    {
        const string text = "Low priority\nSecond relevant line\nThird relevant line\n";
        var spans = new KnowledgeTextImportance[]
        {
            new() { Start = 0, Length = 13, Score = 0.1 },
            new() { Start = 13, Length = 21, Score = 0.8 },
            new() { Start = 34, Length = 20, Score = 0.9 }
        };

        var result = KnowledgeEvidenceSelection.Select(text, 30, spans);

        Assert.AreEqual("Second relevant line\nThird relevant line", result);
    }

    [TestMethod]
    public void TechnicalLookingLinesDoNotBypassTheBudget()
    {
        const string text = "<schema>irrelevant</schema>\nFunction ByVal example\nRelevant evidence\n";
        var span = new KnowledgeTextImportance
        {
            Start = text.IndexOf("Relevant evidence", StringComparison.Ordinal),
            Length = 17,
            Score = 1
        };

        var result = KnowledgeEvidenceSelection.Select(text, 10, [span]);

        Assert.AreEqual("Relevant evidence", result);
    }

    [TestMethod]
    public void GpuCompressionRejectsCpuOnlyWeightsAndUsesPortableWeightsWhenAvailable()
    {
        var directory = Path.Combine(Path.GetTempPath(), "FlowBloxCompression", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "onnx"));
            File.WriteAllText(Path.Combine(directory, "onnx", "model_int8.onnx"), "cpu-only-fixture");
            Assert.ThrowsExactly<FileNotFoundException>(() => OnnxKnowledgeCompressor.ResolveModelPath(directory, AiExecutionProviders.DirectML));
            var portable = Path.Combine(directory, "onnx", "model.onnx");
            File.WriteAllText(portable, "portable-fixture");
            Assert.AreEqual(portable, OnnxKnowledgeCompressor.ResolveModelPath(directory, AiExecutionProviders.DirectML));
            Assert.AreEqual(portable, OnnxKnowledgeCompressor.ResolveModelPath(directory, AiExecutionProviders.CUDA));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }
}

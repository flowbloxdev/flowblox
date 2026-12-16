using FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;
using Microsoft.ML.Tokenizers;

namespace FlowBloxTest.FlowBlocks.AI.Tokenizer;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class OnnxModelTokenizerTests
{
    [TestMethod]
    public void SentencePieceOffsetsMapToOriginalContext()
    {
        const string original = "Tim lives in Sweden.";
        const string normalized = "▁Tim▁lives▁in▁Sweden.";
        var normalizedTokens = new[]
        {
            new EncodedToken(10, "▁Tim", new Range(0, 4)),
            new EncodedToken(11, "▁Swe", new Range(13, 17)),
            new EncodedToken(12, "den", new Range(17, 20)),
            new EncodedToken(13, ".", new Range(20, 21))
        };

        var mapped = OnnxModelTokenizer.MapSentencePieceOffsetsToOriginal(
            original,
            normalized,
            normalizedTokens);

        Assert.AreEqual("Tim", original[mapped[0].Offset]);
        Assert.AreEqual("Swe", original[mapped[1].Offset]);
        Assert.AreEqual("den", original[mapped[2].Offset]);
        Assert.AreEqual(".", original[mapped[3].Offset]);
    }

    [TestMethod]
    public void WordPieceTokenizerPreservesOffsetsInOriginalContext()
    {
        var modelFolder = Path.Combine(Path.GetTempPath(), $"flowblox-onnx-tokenizer-{Guid.NewGuid():N}");
        Directory.CreateDirectory(modelFolder);

        try
        {
            File.WriteAllLines(Path.Combine(modelFolder, "vocab.txt"),
            [
                "[PAD]", "[UNK]", "[CLS]", "[SEP]", "[MASK]",
                "When", "was", "Berlin", "founded", "?", "The", "city", "in", "1237", "."
            ]);
            File.WriteAllText(
                Path.Combine(modelFolder, "tokenizer_config.json"),
                """{"do_lower_case":false,"do_basic_tokenize":true,"strip_accents":false,"model_max_length":512}""");
            File.WriteAllText(
                Path.Combine(modelFolder, "config.json"),
                """{"model_type":"electra","max_position_embeddings":512}""");

            var tokenizer = OnnxModelTokenizer.Load(modelFolder);
            var questionTokens = tokenizer.EncodeTokens("When was Berlin founded?");
            var context = "The city was founded in 1237.";
            var contextTokens = tokenizer.EncodeTokens(context);
            var founded = contextTokens.Single(token => token.Value == "founded");
            var window = tokenizer.BuildWindow(questionTokens, contextTokens, 0, contextTokens.Count);

            Assert.AreEqual("founded", context[founded.Offset]);
            Assert.AreEqual(2, window.InputIds[0]);
            Assert.AreEqual(3, window.InputIds[window.ContextStartIndex - 1]);
            Assert.IsTrue(window.TokenTypeIds
                .Skip(window.ContextStartIndex)
                .Take(window.ContextTokenCount)
                .All(value => value == 1));
        }
        finally
        {
            Directory.Delete(modelFolder, recursive: true);
        }
    }
}

using FlowBlox.Core.Models.FlowBlocks.AI.Tokenizer;
using FlowBlox.Core.Models.FlowBlocks.AI.OnnxQA;
using Microsoft.ML.Tokenizers;

namespace FlowBloxTest.FlowBlocks.AI
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class OnnxQAFlowBlockTests
    {
        [TestMethod]
        public void BestAnswerSpanIgnoresQuestionAndSpecialTokens()
        {
            var contextTokens = new[]
            {
                new EncodedToken(10, "Alpha", new Range(0, 5)),
                new EncodedToken(11, "Beta", new Range(6, 10))
            };
            var window = new OnnxEncodedWindow(
                [1, 2, 3, 10, 11, 3],
                [1, 1, 1, 1, 1, 1],
                [0, 0, 0, 1, 1, 1],
                contextStartIndex: 3,
                contextTokenOffset: 0,
                contextTokenCount: 2);
            var startLogits = new[] { 100f, 90f, 80f, 4f, 3f, 70f };
            var endLogits = new[] { 100f, 90f, 80f, 2f, 5f, 70f };

            var result = OnnxQASpanSelector.SelectBestSpan(
                startLogits,
                endLogits,
                window,
                contextTokens,
                maximumAnswerLength: 2);

            Assert.IsNotNull(result);
            Assert.AreEqual(0, result.CharacterStart);
            Assert.AreEqual(10, result.CharacterEnd);
        }

        [TestMethod]
        public void BestAnswerSpanHonorsMaximumAnswerLength()
        {
            var contextTokens = new[]
            {
                new EncodedToken(10, "one", new Range(0, 3)),
                new EncodedToken(11, "two", new Range(4, 7)),
                new EncodedToken(12, "three", new Range(8, 13))
            };
            var window = new OnnxEncodedWindow(
                [1, 2, 10, 11, 12, 3],
                [1, 1, 1, 1, 1, 1],
                [0, 0, 1, 1, 1, 1],
                contextStartIndex: 2,
                contextTokenOffset: 0,
                contextTokenCount: 3);
            var startLogits = new[] { 0f, 0f, 10f, -100f, -100f, 0f };
            var endLogits = new[] { 0f, 0f, 1f, 5f, 100f, 0f };

            var result = OnnxQASpanSelector.SelectBestSpan(
                startLogits,
                endLogits,
                window,
                contextTokens,
                maximumAnswerLength: 2);

            Assert.IsNotNull(result);
            Assert.AreEqual(0, result.CharacterStart);
            Assert.AreEqual(7, result.CharacterEnd);
        }


    }
}

using Microsoft.VisualStudio.TestTools.UnitTesting;
using FlowBlox.SequenceDetection.Util;
using FlowBlox.SequenceDetection;
using FlowBlox.SequenceDetection.Model;

namespace FlowBlox.SequenceDetectionTests.UnitTest
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class SequenceDetectionTest
    {
        [TestMethod]
        [DataRow("Complex_Data", "Salon vegan", 1, "Haartechnik Klang", 1, DisplayName = "Business name across different pages")]
        [DataRow("MultipleMatches_Test", "#1", 10, "#1", 10, DisplayName = "Repeated values")]
        [DataRow("Complex_MultipleMatches",
            "https://www.gelbeseiten.de/gsbiz/168d03a5-77f4-4ba1-bf7a-05812519a5be", 50,
            "https://www.gelbeseiten.de/gsbiz/aaa1e245-35ec-4232-aa3b-8e72d4fe8b9a", 11,
            DisplayName = "Links across pages with different match counts")]
        [DataRow("Complex_MultipleMatches2",
            "https://www.gelbeseiten.de/gsbiz/c837f483-243b-4663-b5cf-f68df0b43818", 15,
            "https://www.gelbeseiten.de/gsbiz/aaa1e245-35ec-4232-aa3b-8e72d4fe8b9a", 11,
            DisplayName = "Links across pages with changed surrounding markup")]
        public void Detect_FindsAReusablePatternAcrossExamples(
            string fixture,
            string firstValue,
            int firstMatchCount,
            string secondValue,
            int secondMatchCount)
        {
            var first = ReadFixture($"{fixture}_C1");
            var second = ReadFixture($"{fixture}_C2");

            var pattern = SequenceDetectionService.Instance.Detect(new SequenceDetectionInputData
            {
                Entries =
                [
                    new SequenceDetectionInputEntry(first, firstValue, firstMatchCount),
                    new SequenceDetectionInputEntry(second, secondValue, secondMatchCount)
                ]
            });

            Assert.IsNotNull(pattern);
            var firstResults = new List<string>();
            var secondResults = new List<string>();
            SequenceSearch.Instance.SearchFor(first, pattern, ref firstResults);
            SequenceSearch.Instance.SearchFor(second, pattern, ref secondResults);
            Assert.HasCount(firstMatchCount, firstResults, "First example");
            Assert.HasCount(secondMatchCount, secondResults, "Second example");
            CollectionAssert.Contains(firstResults, firstValue);
            CollectionAssert.Contains(secondResults, secondValue);
        }

        private static string ReadFixture(string name) =>
            ResourceUtil.GetResourceAsStringRelatedTo<SequenceDetectionTest>(
                typeof(SequenceDetectionTest).Assembly, $"Mockup.HTMLContent_{name}.html");

        [TestMethod]
        public void FindPatternForLargeDocuments_WithOneExpectedResult()
        {
            var padding = string.Concat(Enumerable.Repeat(
                "<record><label>Unrelated content</label></record>\r\n", 30000));
            var first = padding + "<item><value>alpha17</value></item>" + padding;
            var second = padding + "<item><value>beta23</value></item>" + padding;
            var pattern = SequenceDetectionService.Instance.Detect(new SequenceDetectionInputData
            {
                Timeout = 5,
                Entries =
                [
                    new SequenceDetectionInputEntry(first, "alpha17", 1),
                    new SequenceDetectionInputEntry(second, "beta23", 1)
                ]
            });

            Assert.IsNotNull(pattern);
            var firstResults = new List<string>();
            var secondResults = new List<string>();
            SequenceSearch.Instance.SearchFor(first, pattern, ref firstResults);
            SequenceSearch.Instance.SearchFor(second, pattern, ref secondResults);

            CollectionAssert.AreEqual(new[] { "alpha17" }, firstResults);
            CollectionAssert.AreEqual(new[] { "beta23" }, secondResults);
        }

        [TestMethod]
        public void FindPatternForBooksToScrape_ProductRatingWithDuplicateRating()
        {
            var content = ReadFixture("DuplicateMatch_MultilineTermination");
            var pattern = SequenceDetectionService.Instance.Detect(new SequenceDetectionInputData
            {
                Entries =
                [
                    new SequenceDetectionInputEntry(content, "Two", 1)
                ]
            });

            Assert.IsNotNull(pattern);

            var results = new List<string>();
            SequenceSearch.Instance.SearchFor(content, pattern, ref results);

            CollectionAssert.AreEqual(new[] { "Two" }, results);
        }
    }
}

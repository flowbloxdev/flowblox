using FlowBlox.Core.Models.FlowBlocks.Json;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Test.Runtime;
using Newtonsoft.Json.Linq;
using System.Globalization;
using FlowBlox.Core.Enums;

namespace FlowBloxTest.FlowBlocks.Json
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class JPathMultiSelectorFlowBlockTests : FlowBloxTestsBase
    {
        private FlowBloxProject _project;

        [TestInitialize]
        public void TestInitialize()
        {
            _project = new FlowBloxProject();
            FlowBloxProjectManager.Instance.ActiveProject = _project;
        }

        [TestMethod]
        public void Execute_JPathReturnsMultipleMatches_SerializesMatchesAsArray()
        {
            var startFlowBlock = CreateFlowBlock<StartFlowBlock>();
            var selector = CreateFlowBlock<JPathMultiSelectorFlowBlock>(startFlowBlock);
            var resultField = CreateUserField("Ids");
            selector.JsonContent = """
            [
              { "id": "first" },
              { "id": "second" }
            ]
            """;
            selector.MappingEntries.Add(new JPathMultiSelectorMappingEntry
            {
                JPath = "$[*].id",
                Field = resultField
            });
            var runtime = new FlowBloxUnitTestRuntime(_project);

            Assert.IsTrue(selector.Execute(runtime, null));

            var values = selector.GridElementResult.Results
                .Single()
                .FieldValueMappings
                .ToDictionary(x => x.Field, x => x.Value);
            Assert.AreEqual("[\"first\",\"second\"]", values[resultField]);
        }

        [TestMethod]
        public void Execute_RowMappingsPreserveRowsAndFallbackValuesAcrossFields()
        {
            var startFlowBlock = CreateFlowBlock<StartFlowBlock>();
            var selector = CreateFlowBlock<JPathMultiSelectorFlowBlock>(startFlowBlock);
            var idField = CreateUserField("Id");
            var categoryField = CreateUserField("Category");
            selector.JsonContent = """
            [
              { "id": 1, "category": { "name": "Dogs" } },
              { "id": 2, "category": { } },
              { "id": 3 },
              { "id": 4, "category": { "name": "Cats" } }
            ]
            """;
            selector.MappingEntries.Add(new JPathMultiSelectorMappingEntry
            {
                JPath = "$[*].id",
                RowPath = "$[*]",
                Field = idField
            });
            selector.MappingEntries.Add(new JPathMultiSelectorMappingEntry
            {
                JPath = "$[*].category.name",
                RowPath = "$[*]",
                FallbackValue = "No category",
                Field = categoryField
            });
            var runtime = new FlowBloxUnitTestRuntime(_project);

            Assert.IsTrue(selector.Execute(runtime, null));

            var rows = selector.GridElementResult.Results
                .Select(result => result.FieldValueMappings.ToDictionary(mapping => mapping.Field, mapping => mapping.Value))
                .ToList();
            Assert.AreEqual(4, rows.Count);
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4" }, rows.Select(row => row[idField]).ToArray());
            CollectionAssert.AreEqual(
                new[] { "Dogs", "No category", "No category", "Cats" },
                rows.Select(row => row[categoryField]).ToArray());
        }

        [TestMethod]
        public void IgnoreDuplicatesComparesCompleteRowsWithoutMergingDelimiterCollisions()
        {
            var start = CreateFlowBlock<StartFlowBlock>();
            var selector = CreateFlowBlock<JPathMultiSelectorFlowBlock>(start);
            var left = CreateUserField("Left");
            var right = CreateUserField("Right");
            selector.OutputIgnoreDuplicates = true;
            selector.JsonContent = """
            [
              { "left": "a|b", "right": "c" },
              { "left": "a", "right": "b|c" },
              { "left": "a|b", "right": "c" },
              { "left": "other", "right": "value" }
            ]
            """;
            selector.MappingEntries.Add(new JPathMultiSelectorMappingEntry
            {
                JPath = "$[*].left",
                RowPath = "$[*]",
                Field = left
            });
            selector.MappingEntries.Add(new JPathMultiSelectorMappingEntry
            {
                JPath = "$[*].right",
                RowPath = "$[*]",
                Field = right
            });
            var runtime = new FlowBloxUnitTestRuntime(_project);

            Assert.IsTrue(selector.Execute(runtime, null));

            var rows = selector.GridElementResult.Results
                .Select(result => result.FieldValueMappings.ToDictionary(mapping => mapping.Field, mapping => mapping.Value))
                .ToList();
            Assert.HasCount(3, rows);
            CollectionAssert.AreEqual(new[] { "a|b", "a", "other" }, rows.Select(row => row[left]).ToArray());
            CollectionAssert.AreEqual(new[] { "c", "b|c", "value" }, rows.Select(row => row[right]).ToArray());
        }

        [TestMethod]
        [DataRow("de-DE")]
        [DataRow("en-US")]
        [DataRow("fr-FR")]
        public void JsonNumericValuesKeepInvariantSyntaxWhileStringsRemainUnchanged(string culture)
        {
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

                Assert.AreEqual("1000.25", JPathTokenSerializer.Serialize(new JValue(1000.25)));
                Assert.AreEqual("9,8", JPathTokenSerializer.Serialize(new JValue("9,8")));
                Assert.AreEqual(string.Empty, JPathTokenSerializer.Serialize(JValue.CreateNull()));
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [TestMethod]
        [DataRow("de-DE")]
        [DataRow("en-US")]
        public void NumericMappingsRespectEachTargetFieldsDecimalFormat(string culture)
        {
            var previousCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
                var start = CreateFlowBlock<StartFlowBlock>();
                var selector = CreateFlowBlock<JPathMultiSelectorFlowBlock>(start);
                var localized = CreateUserField("LocalizedNumber");
                localized.FieldType.FieldType = FieldTypes.Double;
                localized.FieldType.DecimalSeparator = ",";
                localized.FieldType.GroupSeparator = ".";
                var invariant = CreateUserField("InvariantNumber");
                invariant.FieldType.FieldType = FieldTypes.Double;
                invariant.FieldType.DecimalSeparator = ".";
                invariant.FieldType.GroupSeparator = ",";
                selector.JsonContent = "[{\"value\":1000.25}]";
                foreach (var field in new[] { localized, invariant })
                {
                    selector.MappingEntries.Add(new JPathMultiSelectorMappingEntry
                    {
                        JPath = "$[*].value",
                        RowPath = "$[*]",
                        Field = field
                    });
                }

                Assert.IsTrue(selector.Execute(new FlowBloxUnitTestRuntime(_project), null));

                var values = selector.GridElementResult.Results.Single().FieldValueMappings
                    .ToDictionary(mapping => mapping.Field, mapping => mapping.Value);
                Assert.AreEqual("1000,25", values[localized]);
                Assert.AreEqual("1000.25", values[invariant]);
            }
            finally
            {
                CultureInfo.CurrentCulture = previousCulture;
            }
        }

        [TestMethod]
        public void ValidateObject_FallbackValueWithoutRowPath_ReportsRowPathError()
        {
            var mapping = new JPathMultiSelectorMappingEntry { FallbackValue = "Missing" };

            var errors = mapping.ValidateObject();

            Assert.IsTrue(errors.ContainsKey(nameof(JPathMultiSelectorMappingEntry.RowPath)));
            mapping.RowPath = "$[*]";
            Assert.IsFalse(mapping.ValidateObject().ContainsKey(nameof(JPathMultiSelectorMappingEntry.RowPath)));
        }

    }
}

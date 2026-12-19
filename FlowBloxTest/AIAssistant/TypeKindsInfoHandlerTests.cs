using FlowBlox.AIAssistant.Tools;
using FlowBlox.AIAssistant.Tools.Handler;
using FlowBlox.Core.Models.Components.IO;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.IO;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util.Compression;
using Newtonsoft.Json.Linq;
using System.Collections.ObjectModel;

namespace FlowBloxTest.AIAssistant
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class TypeKindsInfoHandlerTests
    {
        [TestMethod]
        public void GenericNameHelper_CompactsNestedGenericTypesRecursively()
        {
            var compactName = AiAssistantGenericTypeNameHelper.GetCompactTypeName(
                typeof(Dictionary<string, ObservableCollection<FlowBlox.Core.Models.Components.FieldElement>>));

            Assert.AreEqual(
                "System.Collections.Generic.Dictionary<System.String,System.Collections.ObjectModel.ObservableCollection<FMC.FieldElement>>",
                compactName);
        }

        [TestMethod]
        public async Task TableReaderMetadata_DescribesInheritedConditionsAndEditableAssociations()
        {
            var description = await DescribeAsync(typeof(TableReaderFlowBlock));
            var properties = description["kind"]!["properties"]!.Children<JObject>().ToArray();
            var names = properties.Select(property => property.Value<string>("name")).ToArray();

            CollectionAssert.IsSubsetOf(
                new[] { "MappingEntries", "ReferencedTable", "OutputIgnoreDuplicates", "ActivationConditions" },
                names);
            CollectionAssert.DoesNotContain(names, "DefinedManagedObjects");
            CollectionAssert.DoesNotContain(names, "Location");
            CollectionAssert.DoesNotContain(names, "TestDefinitions");

            // The assistant needs both the condition choices and the metadata to edit their nested fields.
            var activationConditions = properties.Single(property => property.Value<string>("name") == "ActivationConditions");
            Assert.AreEqual("ReactiveObject", activationConditions.Value<string>("majorTypeDescriptor"));
            var conditionTypes = new[]
            {
                Compact(typeof(FieldLogicalComparisonCondition)),
                Compact(typeof(LogicalGroupCondition))
            };
            CollectionAssert.AreEquivalent(conditionTypes,
                activationConditions["ui"]!["creatableTypes"]!.Values<string>().ToArray());
            var logicalCondition = description["kind"]!["usedTypes"]!.Children<JObject>()
                .Single(type => type.Value<string>("fullName") == Compact(typeof(LogicalCondition)));
            var supportedTypes = logicalCondition["supportedTypes"]!.Children<JObject>()
                .Select(type => type.Value<string>("fullName")).ToArray();
            CollectionAssert.IsSubsetOf(conditionTypes, supportedTypes);

            var reference = properties.Single(property => property.Value<string>("name") == nameof(TableReaderFlowBlock.ReferencedTable));
            var collection = properties.Single(property => property.Value<string>("name") == nameof(TableReaderFlowBlock.MappingEntries));
            Assert.AreEqual("CLUED", reference.Value<string>("uiFlags"));
            Assert.AreEqual("CLUED", collection.Value<string>("uiFlags"));
            var columnCondition = description["additionalTypeKindsInfo"]!.Children<JObject>()
                .Single(type => type.Value<string>("fullName") == Compact(typeof(TableSelectorColumnCondition)));
            var columnType = columnCondition["properties"]!.Children<JObject>()
                .Single(property => property.Value<string>("name") == nameof(TableSelectorColumnCondition.ColumnType));
            Assert.AreEqual("E", columnType.Value<string>("uiFlags"));
        }

        [TestMethod]
        public async Task DerivedFlowBlockMetadata_IncludesIntermediateDomainBaseMembersByDefault()
        {
            var description = await DescribeAsync(typeof(WebEventFlowBlock));
            var propertyNames = description["kind"]!["properties"]!.Children<JObject>()
                .Select(property => property.Value<string>("name"))
                .ToArray();

            CollectionAssert.Contains(propertyNames, "AssociatedWebBrowser");
            CollectionAssert.Contains(propertyNames, "OutputIgnoreDuplicates");
            CollectionAssert.Contains(propertyNames, "ResultField");
        }

        [TestMethod]
        public async Task AbstractFlowBlockBaseTypes_CanBeQueriedDirectly()
        {
            var baseTypes = new[]
            {
                typeof(FlowBlox.Core.Models.FlowBlocks.Base.BaseFlowBlock),
                typeof(FlowBlox.Core.Models.FlowBlocks.Base.BaseResultFlowBlock),
                typeof(FlowBlox.Core.Models.FlowBlocks.Base.BaseSingleResultFlowBlock),
                typeof(FlowBlox.Core.Models.FlowBlocks.Base.BasePipeFlowBlock),
                typeof(FlowBlox.Core.Models.FlowBlocks.Base.BaseMultiResultCollectorFlowBlock),
                typeof(FlowBlox.Core.Models.FlowBlocks.Base.BaseSingleResultCollectorFlowBlock)
            };

            foreach (var baseType in baseTypes)
            {
                var description = await DescribeAsync(baseType);
                Assert.AreEqual(Compact(baseType), description["kind"]!["fullName"]!.Value<string>());
            }
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task ManagedObjectMetadata_ExposesEditableFieldsWithoutFrameworkProperties(bool useManagedObjectTool)
        {
            ToolHandlerBase handler = useManagedObjectTool
                ? new GetManagedObjectKindsInfoHandler()
                : new GetTypeKindsInfoHandler();
            var description = await DescribeAsync(typeof(SQLTable), handler);
            var properties = description["kind"]!["properties"]!.Children<JObject>()
                .ToDictionary(property => property.Value<string>("name")!);

            CollectionAssert.IsSubsetOf(new[] { "Name", "RequiredFields" }, properties.Keys.ToArray());
            foreach (var hidden in new[] { "HandleRequirements", "HasErrors", "Icon16", "Icon32", "Version" })
                Assert.IsFalse(properties.ContainsKey(hidden), hidden);

            Assert.AreEqual("[FLD]", properties[nameof(SQLTable.SQLStatement)].Value<string>("uiFlags"));
            Assert.AreEqual("[FLD]", properties[nameof(SQLTable.DbType)].Value<string>("uiFlags"));
            Assert.IsNull(properties[nameof(SQLTable.UseFieldValuesAsParameters)]["uiFlags"]);
            Assert.AreEqual("DBConnection",
                properties[nameof(SQLTable.SQLConnectionstring)]["ui"]?["toolboxCategory"]?.Value<string>());
        }

        private static async Task<JObject> DescribeAsync(Type type, ToolHandlerBase? handler = null)
        {
            var manager = FlowBloxProjectManager.Instance;
            var previous = manager.ActiveProject;
            manager.ActiveProject = new FlowBloxProject();
            ToolHandlerUtilities.ClearSessionCache();
            try
            {
                var response = await (handler ?? new GetTypeKindsInfoHandler()).HandleAsync(
                    new JObject { ["typeFullName"] = type.FullName },
                    CancellationToken.None);
                Assert.IsTrue(response.Ok, $"{type.Name}: {response.Error}");
                return TypeDescriptionCompactionLayerTests.Expand(response.Result);
            }
            finally
            {
                ToolHandlerUtilities.ClearSessionCache();
                manager.ActiveProject = previous;
            }
        }

        private static string Compact(Type type) =>
            AiAssistantTypeAliasHelper.CompressTypeName(type.FullName!);

    }
}

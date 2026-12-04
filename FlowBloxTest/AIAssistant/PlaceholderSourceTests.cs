using FlowBlox.AIAssistant.Tools.Handler;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class PlaceholderSourceTests
{
    [TestMethod]
    [DataRow(null)]
    [DataRow("[]")]
    [DataRow("[\"Unknown\"]")]
    [DataRow("[0]")]
    [DataRow("\"Vault\"")]
    public async Task Discovery_RejectsMissingEmptyAndInvalidTypeFilters(string? filter)
    {
        var args = new JObject();
        if (filter != null)
            args["types"] = JToken.Parse(filter);
        var result = await new GetPlaceholdersHandler().HandleAsync(args, CancellationToken.None);
        Assert.IsFalse(result.Ok);
        Assert.IsFalse(result.Result.HasValues);
    }

    [TestMethod]
    public async Task Discovery_ReturnsMultipleRequestedSourcesWithoutUnrequestedGroups()
    {
        var previous = FlowBloxProjectManager.Instance.ActiveProject;
        var project = new FlowBloxProject();
        project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Input, FieldTypes.Text, "Title");
        FlowBloxProjectManager.Instance.ActiveProject = project;
        try
        {
            var result = await new GetPlaceholdersHandler().HandleAsync(
                new JObject { ["types"] = new JArray("Fields", "Project", "Fields") }, CancellationToken.None);
            Assert.IsTrue(result.Ok, result.Error);
            Assert.IsTrue(result.Result["fieldPlaceholders"]!.Any(field => field.Value<string>("placeholder") == "$User::Title"));
            Assert.IsTrue(result.Result["projectPlaceholders"]!.Any());
            foreach (var unrequested in new[] { "vaultPlaceholders", "optionPlaceholders", "inputFilePlaceholders", "generationStrategyPlaceholders" })
                Assert.IsNull(result.Result[unrequested]);
        }
        finally
        {
            FlowBloxProjectManager.Instance.ActiveProject = previous;
        }
    }
}

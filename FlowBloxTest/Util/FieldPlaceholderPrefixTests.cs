using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Models.FlowBlocks.Calculation;

namespace FlowBloxTest.Util;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class FieldPlaceholderPrefixTests
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void TextReplacement_ResolvesLongerNamesBeforeTheirPrefixes(bool reverseRegistration)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var names = new[] { "Item", "ItemName", "ItemNameDisplay" };
        if (reverseRegistration)
            Array.Reverse(names);

        foreach (var name in names)
        {
            var field = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Text, name);
            field.StringValue = name switch
            {
                "Item" => "A-01",
                "ItemName" => "Demo item",
                _ => "Demo item display"
            };
        }

        var input = "//*[@title='$User::ItemNameDisplay']/$User::ItemName/$User::Item/$User::ItemNameDisplay";

        Assert.AreEqual(
            "//*[@title='Demo item display']/Demo item/A-01/Demo item display",
            FlowBloxFieldHelper.ReplaceFieldsInString(input));
    }

    [TestMethod]
    public void MathReplacement_BindsLongerNamesAndTheirPrefixesToSeparateParameters()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var shortField = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Integer, "Item");
        shortField.StringValue = "2";
        var longField = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Integer, "ItemCount");
        longField.StringValue = "7";

        var resolved = FlowBloxMathExpressionHelper.ReplaceFieldsInMathExpression(
            "$User::ItemCount + $User::Item + $User::ItemCount",
            out var parameters);

        Assert.AreEqual("p0 + p1 + p0", resolved);
        Assert.HasCount(2, parameters);
        Assert.AreEqual(7, parameters["p0"]);
        Assert.AreEqual(2, parameters["p1"]);
    }

    [TestMethod]
    [DataRow(DbTypes.MSSQL, "@")]
    [DataRow(DbTypes.Oracle, ":")]
    public void SqlReplacement_BindsLongerNamesAndTheirPrefixesToSeparateParameters(DbTypes dbType, string prefix)
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var shortField = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Text, "Item");
        shortField.StringValue = "A-01";
        var longField = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.Text, "ItemName");
        longField.StringValue = "Demo item";
        var query = "SELECT * FROM Items WHERE Name = $User::ItemName OR Alias = $User::ItemName AND Id = $User::Item";

        var resolved = FlowBloxFieldHelper.ReplaceFieldsInSQL(query, dbType, out var parameters);

        Assert.AreEqual($"SELECT * FROM Items WHERE Name = {prefix}0 OR Alias = {prefix}0 AND Id = {prefix}1", resolved);
        Assert.HasCount(2, parameters);
        Assert.AreEqual("Demo item", parameters[prefix + "0"]);
        Assert.AreEqual("A-01", parameters[prefix + "1"]);
    }
}

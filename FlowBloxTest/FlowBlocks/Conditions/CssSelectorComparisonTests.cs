using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;

namespace FlowBloxTest.FlowBlocks.Conditions;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class CssSelectorComparisonTests
{
    [TestMethod]
    [DataRow("<form><input name=username><input type=password></form>", "form > input[type=password]", true)]
    [DataRow("<div data-locator='menu.home'></div>", "[data-locator='menu.home']", true)]
    [DataRow("<div data-locator='menu.home.extra'></div>", "[data-locator='menu.home']", false)]
    [DataRow("<ul><li class=active>Home<li>Other</ul>", "ul > li.active:first-child", true)]
    [DataRow("<form><input name=username></form>", "input[type=password]", false)]
    [DataRow("<!-- <input type=password> --><script>var markup = '<input type=password>';</script>", "input[type=password]", false)]
    public void CssSelector_ChecksMatchingElementsInHtml(string content, string selector, bool hasResults)
    {
        Assert.AreEqual(hasResults, Compare(ComparisonOperator.CssSelectorIsTrue, content, selector));
        Assert.AreEqual(!hasResults, Compare(ComparisonOperator.CssSelectorIsFalse, content, selector));
    }

    [TestMethod]
    [DataRow(null, "input")]
    [DataRow("", "input")]
    [DataRow(" ", "body")]
    [DataRow("<div></div>", null)]
    [DataRow("<div></div>", "")]
    [DataRow("<div></div>", " ")]
    [DataRow("<div></div>", "input[")]
    [DataRow("<div></div>", ":unknown-pseudo-class")]
    public void MissingContentOrInvalidSelector_ReturnsFalseForBothOperators(string content, string selector)
    {
        Assert.IsFalse(Compare(ComparisonOperator.CssSelectorIsTrue, content, selector));
        Assert.IsFalse(Compare(ComparisonOperator.CssSelectorIsFalse, content, selector));
    }

    [TestMethod]
    public void FieldConditions_ResolveSelectorAndReevaluateChangedHtml()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var selector = project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, fieldName: "Selector");
        selector.StringValue = "input[type=password]";
        var content = new FieldElement(FieldTypes.Text)
        {
            StringValue = "<form><input type=password></form>"
        };
        var comparison = new FieldComparisonCondition
        {
            FieldElement = content,
            Operator = ComparisonOperator.CssSelectorIsTrue,
            Value = selector.FullyQualifiedName
        };
        var logicalCondition = new FieldLogicalComparisonCondition
        {
            FieldElement = content,
            Operator = ComparisonOperator.CssSelectorIsFalse,
            Value = selector.FullyQualifiedName
        };

        Assert.IsTrue(comparison.Compare());
        Assert.IsFalse(logicalCondition.Check());

        content.StringValue = "<nav data-locator='menu.home'>Home</nav>";

        Assert.IsFalse(comparison.Compare());
        Assert.IsTrue(logicalCondition.Check());

        selector.StringValue = "[data-locator='menu.home']";

        Assert.IsTrue(comparison.Compare());
        Assert.IsFalse(logicalCondition.Check());
    }

    private static bool Compare(ComparisonOperator op, string content, string selector)
    {
        return new ComparisonCondition
        {
            Operator = op,
            Value = selector
        }.Compare(content);
    }
}

using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks.Calculation;
using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;

namespace FlowBloxTest.FlowBlocks.Calculation;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class MathExpressionInputTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow("12.5 + 7.25", 19.75)]
    [DataRow("(4 + 8 + 12) / 3.0", 8d)]
    [DataRow("(150 - 120) / 120.0 * 100", 25d)]
    [DataRow("3 * 7.5", 22.5)]
    public void WholeTextFieldReferenceSuppliesTheMathExpression(string formula, double expected)
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var source = CreateUserField("Formula");
        source.StringValue = formula;
        var calculate = CreateFlowBlock<MathFlowBlock>(start);
        calculate.MathExpression = source.FullyQualifiedName;
        calculate.ResultField.FieldType.FieldType = FieldTypes.Double;

        CreateRuntimeAndExecute(project);

        Assert.AreEqual(expected, Convert.ToDouble(calculate.ResultField.Value), 0.000001);
    }

    [TestMethod]
    public void WholeTextFieldExpressionBindsNumericFieldsWithSharedPrefixes()
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var shortField = CreateUserField("Item");
        shortField.FieldType.FieldType = FieldTypes.Integer;
        shortField.StringValue = "2";
        var longField = CreateUserField("ItemCount");
        longField.FieldType.FieldType = FieldTypes.Integer;
        longField.StringValue = "7";
        var source = CreateUserField("Formula");
        source.StringValue = "$User::ItemCount + $User::Item + $User::ItemCount";
        var calculate = CreateFlowBlock<MathFlowBlock>(start);
        calculate.MathExpression = source.FullyQualifiedName;

        CreateRuntimeAndExecute(project);

        Assert.AreEqual(16, Convert.ToInt32(calculate.ResultField.Value));
    }

    [TestMethod]
    public void TextFragmentsInsideArithmeticStillRequireNumericFieldTypes()
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var source = CreateUserField("TextOperand");
        source.StringValue = "12";

        Assert.ThrowsExactly<InvalidOperationException>(() =>
            FlowBloxMathExpressionHelper.ReplaceFieldsInMathExpression(source.FullyQualifiedName + " + 1", out _));
    }
}

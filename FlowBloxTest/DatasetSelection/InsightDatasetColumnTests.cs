using System.Globalization;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.UICore.Converters;
using FlowBlox.UICore.ViewModels;

namespace FlowBloxTest.DatasetSelection;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class InsightDatasetColumnTests
{
    [TestMethod]
    public void SameNamedFieldsUseTheirOwnValuesEvenWhenOneIsMissing()
    {
        var mail = new FieldElement(new FormatFlowBlock { Name = "FormatMail" }) { Name = "Content" };
        var attachment = new FieldElement(new FormatFlowBlock { Name = "FormatAttachment" }) { Name = "Content" };
        var mailOnly = new FlowBlockOutDataset
        {
            FieldValueMappings = [new() { Field = mail, Value = "First mail" }]
        };
        var mailWithAttachment = new FlowBlockOutDataset
        {
            FieldValueMappings =
            [
                new() { Field = mail, Value = "Second mail" },
                new() { Field = attachment, Value = "Attachment\r\ntext" }
            ]
        };
        var view = new InsightViewModel([mailOnly, mailWithAttachment], mailOnly);
        var converter = new FlowBlockOutDatasetToValueConverter();
        var culture = CultureInfo.InvariantCulture;

        CollectionAssert.AreEqual(new[] { mail, attachment }, view.ColumnFields.ToArray());
        Assert.AreEqual("First mail", converter.Convert(mailOnly, typeof(string), view.ColumnFields[0], culture));
        Assert.IsNull(converter.Convert(mailOnly, typeof(string), view.ColumnFields[1], culture));
        Assert.AreEqual("Second mail", converter.Convert(mailWithAttachment, typeof(string), view.ColumnFields[0], culture));
        Assert.AreEqual("Attachment text", converter.Convert(mailWithAttachment, typeof(string), view.ColumnFields[1], culture));
        Assert.AreEqual("First mail", converter.Convert(mailOnly, typeof(string), "Content", culture));
    }
}

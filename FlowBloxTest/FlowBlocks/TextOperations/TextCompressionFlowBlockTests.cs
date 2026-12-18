using FlowBlox.Core.Models.FlowBlocks.SequenceFlow;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util.TextCompression;

namespace FlowBloxTest.FlowBlocks.TextOperations;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class TextCompressionFlowBlockTests : FlowBloxTestsBase
{
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BothPipesUseTheSameFormatAndRestoreTheInputInTheRuntime(bool normalizeWhitespace)
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var source = CreateUserField("Content");
        var shared = new string('s', 200) + "\t  repeated\n";
        source.StringValue = "Source A\n" + shared + "Source B\n" + shared + "Source C\n" + shared;
        var compress = CreateFlowBlock<TextCompressionFlowBlock>(start);
        compress.CollapseWhitespace = normalizeWhitespace;
        compress.ReplaceLineBreaks = normalizeWhitespace;
        compress.InputField = source;
        var decompress = CreateFlowBlock<TextDecompressionFlowBlock>(compress);
        decompress.InputField = compress.ResultField;

        CreateRuntimeAndExecute(project);

        Assert.IsLessThan(source.StringValue.Length, compress.ResultField.StringValue.Length);
        StringAssert.StartsWith(compress.ResultField.StringValue, "TEXT-COMPRESSION/1\nPrefix: ");
        StringAssert.Contains(compress.ResultField.StringValue, "\nText:\n");
        var expected = normalizeWhitespace ? source.StringValue.Replace("\t  ", " ").Replace('\n', ' ') : source.StringValue;
        Assert.AreEqual(expected, decompress.ResultField.StringValue);
    }

    [TestMethod]
    [DataRow(true, true, "--- SOURCE ---\nEmail subject Body")]
    [DataRow(true, false, "--- SOURCE ---\nEmail subject\r\nBody")]
    [DataRow(false, true, "--- SOURCE ---\nEmail\t  subject Body")]
    [DataRow(false, false, "--- SOURCE ---\nEmail\t  subject\r\nBody")]
    public void WhitespaceOptionsAreIndependent(bool collapseWhitespace, bool replaceLineBreaks, string expected)
    {
        var project = new FlowBloxProject();
        FlowBloxProjectManager.Instance.ActiveProject = project;
        var start = CreateFlowBlock<StartFlowBlock>();
        var source = CreateUserField("Content");
        source.StringValue = "--- SOURCE ---\nEmail\t  subject\r\nBody";
        var compress = CreateFlowBlock<TextCompressionFlowBlock>(start);
        Assert.IsTrue(compress.CollapseWhitespace);
        Assert.IsTrue(compress.ReplaceLineBreaks);
        compress.CollapseWhitespace = collapseWhitespace;
        compress.ReplaceLineBreaks = replaceLineBreaks;
        compress.InputField = source;

        CreateRuntimeAndExecute(project);

        Assert.AreEqual(expected, ReferencedTextFormat.Decompress(compress.ResultField.StringValue, default));
    }
}

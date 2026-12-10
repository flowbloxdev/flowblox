using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Util.Knowledge;

namespace FlowBloxTest.FlowBlocks.Knowledge;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class KnowledgeEvidenceCompressionTests
{
    [TestMethod]
    public void SchemaSelectionRetainsOrderedNamesCasingAndNonSharedConstraints()
    {
        var source = "[3] Transfer manual\nSource: source-key\n"
            + "<definitions xmlns:s=\"http://www.w3.org/2001/XMLSchema\" targetNamespace=\"urn:transfer\">"
            + "<s:element name=\"InsertPERSON\"><s:complexType><s:sequence>"
            + "<s:element name=\"NAME\" type=\"s:string\" minOccurs=\"0\" maxOccurs=\"1\"/>"
            + "<s:element name=\"Pwd\" type=\"s:string\" minOccurs=\"1\" maxOccurs=\"1\"/>"
            + "</s:sequence></s:complexType></s:element>"
            + "<s:element name=\"InsertCOMPANY\"><s:complexType><s:sequence>"
            + "<s:element name=\"UNRELATED\" type=\"s:string\"/>"
            + "</s:sequence></s:complexType></s:element></definitions>";

        var result = KnowledgeStructuredEvidence.Select(source, "Create XML for a person")!;

        StringAssert.Contains(result, "[3]\nSource: source-key");
        StringAssert.Contains(result, "targetNamespace=\"urn:transfer\"");
        StringAssert.Contains(result, "type=\"s:string\"");
        StringAssert.Contains(result, "name=\"NAME\" minOccurs=\"0\"");
        StringAssert.Contains(result, "name=\"Pwd\" minOccurs=\"1\"");
        Assert.IsTrue(result.IndexOf("name=\"NAME\"", StringComparison.Ordinal) < result.IndexOf("name=\"Pwd\"", StringComparison.Ordinal));
        Assert.IsFalse(result.Contains("UNRELATED", StringComparison.Ordinal));
    }

    [TestMethod]
    public void AnnotatedSchemaIsKeptVerbatimInsteadOfDroppingItsRules()
    {
        const string schema = "<s:element name=\"InsertPERSON\"><s:complexType><s:sequence>"
            + "<s:element name=\"NAME\"><s:annotation><s:documentation>Must be provided</s:documentation>"
            + "</s:annotation></s:element></s:sequence></s:complexType></s:element>";

        var result = KnowledgeStructuredEvidence.Select(schema, "person XML");

        Assert.AreEqual(schema, result);
    }

    [TestMethod]
    public void MethodSectionSelectionPreservesWrappedParametersAndStopsAtNextMethod()
    {
        const string text = "[2] Manual\nSource: source-key\nGeneral introduction\n"
            + "2.1. InsertPERSON\nBIRTHCOUNTRY Country code\nnumeric\nrequired; see appendix\n"
            + "PWD Upload password\n2.2. InsertCOMPANY\nUnrelated company fields";

        var result = KnowledgeStructuredEvidence.Select(text, "Example XML for a person")!;

        StringAssert.Contains(result, "BIRTHCOUNTRY Country code\nnumeric\nrequired; see appendix");
        StringAssert.Contains(result, "PWD Upload password");
        Assert.IsFalse(result.Contains("Unrelated company", StringComparison.Ordinal));
    }

    [TestMethod]
    public void ImportanceSelectionReturnsSourceLinesAndKeepsWrappedTechnicalRowsBeyondSoftBudget()
    {
        const string text = "[1] Manual\nSource: source-key\nOptional prose\nBIRTHCOUNTRY Country code\n"
            + "numeric\nrequired; see appendix\nNAME Person name\nOther prose\n";

        var result = KnowledgeEvidenceSelection.Select(text, "person", 20, []);

        StringAssert.Contains(result, "BIRTHCOUNTRY Country code\nnumeric\nrequired; see appendix\nNAME Person name");
        Assert.IsTrue(result.Length > 20);
        foreach (var line in result.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            StringAssert.Contains(text, line);
    }

    [TestMethod]
    public void NumericLookupMappingsSurviveWhenImportanceBudgetIsAlreadyExhausted()
    {
        const string text = "[1] Manual\nSource: source-key\nIntroduction\n"
            + "Unrelated prose\nMore prose\nMore prose\nMore prose\nMore prose\n"
            + "Country values\n004 Germany\n276 Ghana\n";

        var result = KnowledgeEvidenceSelection.Select(text, "create participant", 20, []);

        StringAssert.Contains(result, "Country values\n004 Germany\n276 Ghana");
        Assert.IsTrue(result.Length > 20);
    }

    [TestMethod]
    public void GpuCompressionRejectsCpuOnlyWeightsAndUsesPortableWeightsWhenAvailable()
    {
        var directory = Path.Combine(Path.GetTempPath(), "FlowBloxCompression", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(directory, "onnx"));
            File.WriteAllText(Path.Combine(directory, "onnx", "model_int8.onnx"), "cpu-only-fixture");
            Assert.ThrowsExactly<FileNotFoundException>(() => OnnxKnowledgeCompressor.ResolveModelPath(directory, AiExecutionProviders.DirectML));
            var portable = Path.Combine(directory, "onnx", "model.onnx");
            File.WriteAllText(portable, "portable-fixture");
            Assert.AreEqual(portable, OnnxKnowledgeCompressor.ResolveModelPath(directory, AiExecutionProviders.DirectML));
            Assert.AreEqual(portable, OnnxKnowledgeCompressor.ResolveModelPath(directory, AiExecutionProviders.CUDA));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, true);
        }
    }
}

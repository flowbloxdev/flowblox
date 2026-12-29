using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Util.DistributedData;
using Newtonsoft.Json;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class DistributedScriptInputFileTests
{
    [TestMethod]
    public void ScriptFieldIsResolvedOnlyAfterInputOverridesAndTracksTheSelectedModel()
    {
        const string qwen = "download_qwen3_4b_instruct_2507_onnx.py";
        const string phi = "download_phi4_mini_instruct_onnx.py";
        var field = new FieldElement { UserField = true, UserFieldType = UserFieldTypes.Input,
            Name = "ModelScript", DefaultValue = qwen };
        var file = new FlowBloxInputFile { RelativePath = "model.py", DistributedScriptFileName = field.FullyQualifiedName,
            SyncMode = FlowBloxInputFileSyncMode.AlwaysOverwrite, AllowInheritance = false };
        var project = new FlowBloxProject { UserFields = [field], InputFiles = [file] };
        var directory = Directory.CreateTempSubdirectory("FlowBlox-ModelScript-");
        try
        {
            var target = Path.Combine(directory.FullName, file.RelativePath);
            FlowBloxInputFileHelper.PrepareInputDirectory(project, directory.FullName, deferScriptFields: true);
            Assert.IsFalse(File.Exists(target));
            foreach (var (value, script, folder) in new[] { (phi, phi, "phi4"), ("", qwen, "qwen3") })
            {
                field.StringValue = value;
                FlowBloxInputFileHelper.PrepareInputDirectory(project, directory.FullName);
                var source = DistributedDataCatalog.ResolvePath(DistributedDataCatalog.PythonType, script);
                CollectionAssert.AreEqual(File.ReadAllBytes(source), File.ReadAllBytes(target));
                var link = FlowBloxInputFileHelper.ReplaceInputFilePlaceholders("$InputFile::GenAIModelFolder", project, file);
                Assert.AreEqual("$Project::InputDirectory/local-ai/" + folder, link);
                Assert.AreEqual("$User::ModelScript", file.DistributedScriptFileName);
            }
            field.LoVType = LoVType.PossibleValues;
            field.ListOfValues = [new ValueItem { Value = qwen }];
            field.StringValue = phi;
            Assert.ThrowsExactly<FlowBlox.Core.Exceptions.InputFileMaterializationException>(() =>
                FlowBloxInputFileHelper.PrepareInputDirectory(project, directory.FullName));
            field.LoVType = LoVType.Suggestion;
            field.StringValue = "../other.py";
            Assert.ThrowsExactly<FlowBlox.Core.Exceptions.InputFileMaterializationException>(() =>
                FlowBloxInputFileHelper.PrepareInputDirectory(project, directory.FullName));
            CollectionAssert.AreEqual(File.ReadAllBytes(DistributedDataCatalog.ResolvePath(DistributedDataCatalog.PythonType, qwen)),
                File.ReadAllBytes(target));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void ReferencedScript_RoundTripsAndRefreshesTheRenamedInputFile()
    {
        const string script = "download_qwen3_4b_instruct_2507_onnx.py";
        var source = DistributedDataCatalog.ResolvePath(DistributedDataCatalog.PythonType, script);
        Assert.IsNotNull(source);
        var input = new FlowBloxInputFile
        {
            RelativePath = "scripts/provision.py",
            ContentBase64 = "Y3VzdG9t",
            DistributedScriptFileName = script,
            Command = "python \"$InputFile::Path\"",
            SyncMode = FlowBloxInputFileSyncMode.AlwaysOverwrite
        };
        var restored = JsonConvert.DeserializeObject<FlowBloxInputFile>(JsonConvert.SerializeObject(input));
        Assert.IsNotNull(restored);
        Assert.IsNull(restored.ContentBase64);

        var directory = Directory.CreateTempSubdirectory("FlowBlox-DistributedScript-");
        try
        {
            var target = Path.Combine(directory.FullName, "scripts", "provision.py");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, "An older local version.");
            var project = new FlowBloxProject();
            FlowBloxInputFileHelper.EnsureInputFileExists(project, restored, directory.FullName);

            Assert.AreEqual(script, restored.DistributedScriptFileName);
            CollectionAssert.AreEqual(File.ReadAllBytes(source), File.ReadAllBytes(target));
            Assert.AreEqual(input.Command, restored.Command);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [TestMethod]
    public void MissingDistributedScript_DoesNotOverwriteTheExistingInputFile()
    {
        var directory = Directory.CreateTempSubdirectory("FlowBlox-DistributedScript-");
        try
        {
            const string original = "Previously materialized script.";
            var input = new FlowBloxInputFile
            {
                RelativePath = "provision.py",
                DistributedScriptFileName = $"missing-{Guid.NewGuid():N}.py",
                SyncMode = FlowBloxInputFileSyncMode.AlwaysOverwrite
            };
            var target = Path.Combine(directory.FullName, input.RelativePath);
            File.WriteAllText(target, original);

            var failure = Assert.ThrowsExactly<FlowBlox.Core.Exceptions.InputFileMaterializationException>(() =>
                FlowBloxInputFileHelper.EnsureInputFileExists(new FlowBloxProject(), input, directory.FullName));
            Assert.IsInstanceOfType<FileNotFoundException>(failure.InnerException);
            Assert.AreEqual(original, File.ReadAllText(target));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}

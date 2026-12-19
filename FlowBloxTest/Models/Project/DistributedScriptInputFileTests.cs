using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.DistributedData;
using Newtonsoft.Json;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class DistributedScriptInputFileTests
{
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

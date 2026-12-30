using FlowBlox.Core.Util;
using FlowBlox.Core.Runner.Serialization;
using FlowBlox.Core.Models.Components;

namespace FlowBloxTest.Util;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class PathNormalizationTests
{
    [TestMethod]
    [DataRow(@"test\test2/file.csv", '/', "test/test2/file.csv")]
    [DataRow(@"test\test2/file.csv", '\\', @"test\test2\file.csv")]
    [DataRow(@"C:\data/file.csv", '/', "C:/data/file.csv")]
    [DataRow("/mnt/data/file.csv", '\\', @"\mnt\data\file.csv")]
    [DataRow("", '/', "")]
    public void Separators_NormalizeForEitherPlatformWithoutMappingRoots(string input, char separator, string expected)
    {
        Assert.AreEqual(expected, IOUtil.NormalizeDirectorySeparators(input, separator));
    }

    [TestMethod]
    public void RelativeParts_CombineIntoANativePathWithoutChangingTheirStoredValues()
    {
        const string relative = @"test\test2/file.csv";
        var root = Path.GetTempPath();
        var combined = Path.Combine(root, IOUtil.NormalizeDirectorySeparators(relative));
        Assert.AreEqual(Path.Combine(root, "test", "test2", "file.csv"), combined);
        Assert.IsFalse(Path.IsPathRooted(IOUtil.NormalizeDirectorySeparators(relative)));
    }

    [TestMethod]
    public void NormalizePath_TrimmingKeepsTheFilesystemRootIntact()
    {
        var root = Path.GetPathRoot(Path.GetTempPath())!;
        Assert.AreEqual(root, IOUtil.NormalizePath(root, trimTrailingDirectorySeparator: true));
    }

    [TestMethod]
    public void PathOptions_NormalizeConsumedValuesWithoutRewritingTextOptionsOrStorage()
    {
        const string raw = @"nested\part/sub";
        var path = new OptionElement("Paths.NormalizationTest", raw, "", OptionElement.OptionType.Text);
        var text = new OptionElement("Test.Pattern", raw, "", OptionElement.OptionType.Text);
        Assert.AreEqual(Path.Combine("nested", "part", "sub"), path.Value);
        Assert.AreEqual(raw, path.PersistentValue);
        Assert.AreEqual(raw, text.Value);
    }
    [TestMethod]
    public void RunnerFiles_MixedRelativeSeparatorsRoundTripAtTheIoBoundary()
    {
        var root = Path.Combine(Path.GetTempPath(), "FlowBlox-PathTests-" + Guid.NewGuid().ToString("N"));
        var mixedPath = Path.Combine(root, @"requests\nested/request.json");
        try
        {
            RunnerJson.WriteFile(mixedPath, new Dictionary<string, string> { ["pattern"] = @"keep\this/value" });
            var nativePath = Path.Combine(root, "requests", "nested", "request.json");
            Assert.IsTrue(File.Exists(nativePath));
            var result = RunnerJson.ReadFile<Dictionary<string, string>>(mixedPath);
            Assert.AreEqual(@"keep\this/value", result["pattern"]);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}

using System.Text;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Json;
using Newtonsoft.Json;

namespace FlowBloxTest.FlowBlocks;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class InputFileInheritanceTests
{
    private string _directory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FlowBloxInheritance", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup() => Directory.Delete(_directory, recursive: true);

    [TestMethod]
    public void SerializedLink_ReusesCachedDefinitionUntilProjectIsReloaded_WithoutDuplicatingPayload()
    {
        var child = new FlowBloxProject
        {
            InputFiles = [new FlowBloxInputFile
            {
                RelativePath = "templates/sources.xlsx",
                ContentBytes = [1, 2, 3]
            }]
        };
        var childPath = WriteProject("child", child);
        var block = new ExecuteProjectFlowBlock { Name = "SearchSources", ProjectFile = childPath };
        var file = new FlowBloxInputFile { RelativePath = "sources.xlsx", Command = "local-command" };
        var parent = new FlowBloxProject { FlowBlocks = [block], InputFiles = [file] };
        FlowBloxInputFileInheritance.Inherit(parent, file, block, "templates/sources.xlsx");
        var restored = FlowBloxProject.FromFile(WriteProject("parent", parent));
        var inherited = restored.InputFiles.Single();
        Assert.AreEqual("SearchSources", inherited.InheritFromExecuteProject);
        Assert.IsTrue(string.IsNullOrEmpty(inherited.ContentBase64));
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, inherited.ContentBytes);
        child.InputFiles[0].ContentBytes = [4, 5, 6, 7];
        WriteProject("child", child);
        CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, inherited.ContentBytes);
        Assert.AreEqual("local-command", inherited.Command);

        var reloaded = FlowBloxProject.FromFile(WriteProject("parent", parent));
        CollectionAssert.AreEqual(new byte[] { 4, 5, 6, 7 }, reloaded.InputFiles.Single().ContentBytes);
    }

    [TestMethod]
    public void ReplacingInheritedContent_DetachesSource()
    {
        var block = new ExecuteProjectFlowBlock { Name = "Removed" };
        var file = new FlowBloxInputFile { InheritFromRelativePath = "source.xlsx", InheritFromExecuteProject = block.Name };
        file.ContentBytes = Encoding.UTF8.GetBytes("local");
        Assert.IsFalse(file.IsInherited);
        Assert.AreEqual("local", Encoding.UTF8.GetString(file.ContentBytes));
    }

    [TestMethod]
    public void CircularProjectLinks_FailWithControlledError()
    {
        var firstPath = Path.Combine(_directory, "first.fbprj");
        var secondPath = Path.Combine(_directory, "second.fbprj");
        var firstBlock = new ExecuteProjectFlowBlock { Name = "Second", ProjectFile = secondPath };
        var secondBlock = new ExecuteProjectFlowBlock { Name = "First", ProjectFile = firstPath };
        var first = new FlowBloxProject
        {
            FlowBlocks = [firstBlock],
            InputFiles = [new FlowBloxInputFile
            {
                RelativePath = "source",
                InheritFromRelativePath = "source",
                InheritFromExecuteProject = firstBlock.Name
            }]
        };
        var second = new FlowBloxProject
        {
            FlowBlocks = [secondBlock],
            InputFiles = [new FlowBloxInputFile
            {
                RelativePath = "source",
                InheritFromRelativePath = "source",
                InheritFromExecuteProject = secondBlock.Name
            }]
        };
        WriteProject("first", first);
        WriteProject("second", second);
        var restored = FlowBloxProject.FromFile(firstPath);
        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => restored.InputFiles[0].ContentBytes);
        StringAssert.Contains(exception.Message, "Circular input file inheritance");
    }

    [TestMethod]
    public void UnlinkedExecuteProject_CannotSupplyInheritedContent()
    {
        Assert.ThrowsExactly<InvalidOperationException>(() => FlowBloxInputFileInheritance.Inherit(
            new FlowBloxProject(),
            new FlowBloxInputFile(),
            new ExecuteProjectFlowBlock(),
            "source.xlsx"));
    }

    [TestMethod]
    public void MissingSource_FailsBeforeReplacingExistingContent()
    {
        var path = WriteProject("empty", new FlowBloxProject());
        var block = new ExecuteProjectFlowBlock { ProjectFile = path };
        var parent = new FlowBloxProject { FlowBlocks = [block] };
        var target = new FlowBloxInputFile { ContentBytes = [7] };
        Assert.ThrowsExactly<FileNotFoundException>(() => FlowBloxInputFileInheritance.Inherit(
            parent,
            target,
            block,
            "missing.xlsx"));
        CollectionAssert.AreEqual(new byte[] { 7 }, target.ContentBytes);
    }

    [TestMethod]
    public void RenamedSourceBlock_ThrowsNotFoundInsteadOfFollowingTheObject()
    {
        var sourcePath = WriteProject("child", new FlowBloxProject
        {
            InputFiles = [new FlowBloxInputFile { RelativePath = "source.xlsx", ContentBytes = [1, 2, 3] }]
        });
        var block = new ExecuteProjectFlowBlock { Name = "SearchSources", ProjectFile = sourcePath };
        var file = new FlowBloxInputFile { RelativePath = "target.xlsx" };
        var parent = new FlowBloxProject { FlowBlocks = [block], InputFiles = [file] };
        FlowBloxInputFileInheritance.Inherit(parent, file, block, "source.xlsx");
        block.Name = "Renamed";

        Assert.ThrowsExactly<KeyNotFoundException>(() => file.ContentBytes);
        Assert.AreEqual("SearchSources", file.InheritFromExecuteProject);
    }

    [TestMethod]
    public void RemovedSourceBlock_ThrowsNotFoundOnContentAccess()
    {
        var file = new FlowBloxInputFile
        {
            RelativePath = "target.xlsx",
            InheritFromExecuteProject = "Missing",
            InheritFromRelativePath = "source.xlsx"
        };
        var project = new FlowBloxProject { InputFiles = [file] };
        FlowBloxInputFileInheritance.AttachToProject(project);
        Assert.ThrowsExactly<KeyNotFoundException>(() => file.ContentBytes);
    }

    private string WriteProject(string name, FlowBloxProject project)
    {
        var path = Path.Combine(_directory, name + ".fbprj");
        File.WriteAllText(path, JsonConvert.SerializeObject(project, JsonSettings.ProjectExport()));
        return path;
    }
}

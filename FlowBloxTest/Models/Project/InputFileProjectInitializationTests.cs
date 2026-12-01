using FlowBlox.Core.Constants;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;

namespace FlowBloxTest.Models.Project;

[TestClass]
[DoNotParallelize]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class InputFileProjectInitializationTests
{
    private string _directory = null!;
    private string _oldInputDirectory = null!;
    private FlowBloxProject? _oldProject;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "FlowBloxInputFailureTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir);
        _oldInputDirectory = option.Value;
        option.Value = _directory;
        _oldProject = FlowBloxProjectManager.Instance.ActiveProject;
    }

    [TestCleanup]
    public void Cleanup()
    {
        FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir).Value = _oldInputDirectory;
        FlowBloxProjectManager.Instance.ActiveProject = _oldProject;
        Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    public void OpeningProject_PropagatesInputFailure()
    {
        var project = CreateBlockedProject();

        var error = Assert.ThrowsExactly<InputFileMaterializationException>(
            () => FlowBloxProjectManager.Instance.ActiveProject = project);

        Assert.AreEqual(project.ProjectInputDirectory, error.InputDirectory);
    }

    [TestMethod]
    public void ScopedInitialization_PropagatesInputFailureInsteadOfStartingWithMissingFiles()
    {
        var project = CreateBlockedProject();

        var error = Assert.ThrowsExactly<InputFileMaterializationException>(
            () => FlowBloxProjectManager.Instance.InitializeScopedProject(project));

        Assert.AreEqual(project.ProjectInputDirectory, error.InputDirectory);
        Assert.IsInstanceOfType<IOException>(error.InnerException);
    }

    private FlowBloxProject CreateBlockedProject()
    {
        var project = new FlowBloxProject
        {
            ProjectName = "BlockedInput",
            InputFiles = [new FlowBloxInputFile { RelativePath = "settings.txt", ContentBytes = [1] }]
        };
        File.WriteAllText(project.ProjectInputDirectory, "occupied");
        return project;
    }
}

using FlowBlox.Core.Models.Project.Launcher;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class LocalProjectFilesTests
{
    private string _directory = null!;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "flowblox-project-discovery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    [TestCleanup]
    public void Cleanup()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    [DataRow("backup")]
    [DataRow("_backup")]
    [DataRow("special_projects/backups")]
    [DataRow("special_projects/ProjectBackupCopy")]
    [DataRow("special_projects/BACKUPS/archive")]
    public void DoesNotDiscoverProjectsInsideBackupDirectories(string relativeDirectory)
    {
        var excludedDirectory = Path.Combine(_directory, relativeDirectory);
        Directory.CreateDirectory(excludedDirectory);
        File.WriteAllText(Path.Combine(excludedDirectory, "saved.fbprj"), "{}");
        var working = Path.Combine(_directory, "working.fbprj");
        File.WriteAllText(working, "{}");

        CollectionAssert.AreEquivalent(new[] { working }, LocalProjectFiles.Enumerate(_directory).ToArray());
    }

    [TestMethod]
    public void IncludesOrdinarySubdirectoriesAndProjectNamesContainingBackup()
    {
        var nestedDirectory = Path.Combine(_directory, "special_projects", "archive");
        Directory.CreateDirectory(nestedDirectory);
        var rootProject = Path.Combine(_directory, "backup-management.fbprj");
        var nestedProject = Path.Combine(nestedDirectory, "backup-planner.FBPRJ");
        File.WriteAllText(rootProject, "{}");
        File.WriteAllText(nestedProject, "{}");

        CollectionAssert.AreEquivalent(
            new[] { rootProject, nestedProject },
            LocalProjectFiles.Enumerate(_directory).ToArray());
    }
}

using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
[DoNotParallelize]
public sealed class LocalProjectFilesTests
{
    private string _directory = null!;
    private FlowBloxOptions _options = null!;
    private OptionElement? _previousExcludedFolders;

    [TestInitialize]
    public void Initialize()
    {
        _directory = Path.Combine(Path.GetTempPath(), "flowblox-project-discovery-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
        _options = FlowBloxOptions.GetOptionInstance();
        _options.OptionCollection.Remove(OptionsConstants.ProjectsExcludedFolders, out _previousExcludedFolders);
        _options.InitDefaults(false);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_previousExcludedFolders == null)
            _options.OptionCollection.Remove(OptionsConstants.ProjectsExcludedFolders);
        else
            _options.OptionCollection[OptionsConstants.ProjectsExcludedFolders] = _previousExcludedFolders;

        Directory.Delete(_directory, recursive: true);
    }

    [TestMethod]
    [DataRow("bak")]
    [DataRow("_bak")]
    [DataRow("special_projects/backups")]
    [DataRow("special_projects/_BACKUPS/archive")]
    [DataRow("special_projects/AGENT_WORK")]
    [DataRow("temp")]
    [DataRow("special_projects/_TEMP/archive")]
    public void DoesNotDiscoverProjectsInsideDefaultExcludedFolders(string relativeDirectory)
    {
        var excludedDirectory = Path.Combine(_directory, relativeDirectory);
        Directory.CreateDirectory(excludedDirectory);
        File.WriteAllText(Path.Combine(excludedDirectory, "saved.fbprj"), "{}");
        var working = Path.Combine(_directory, "working.fbprj");
        File.WriteAllText(working, "{}");

        CollectionAssert.AreEquivalent(new[] { working }, LocalProjectFiles.Enumerate(_directory).ToArray());
    }

    [TestMethod]
    public void IncludesUnlistedFolderNamesAndProjectNamesContainingBackup()
    {
        var nestedDirectory = Path.Combine(_directory, "_backup", "ProjectBackupCopy", "agent_workspace");
        Directory.CreateDirectory(nestedDirectory);
        var rootProject = Path.Combine(_directory, "backup-management.fbprj");
        var nestedProject = Path.Combine(nestedDirectory, "backup-planner.FBPRJ");
        File.WriteAllText(rootProject, "{}");
        File.WriteAllText(nestedProject, "{}");

        CollectionAssert.AreEquivalent(
            new[] { rootProject, nestedProject },
            LocalProjectFiles.Enumerate(_directory).ToArray());
    }

    [TestMethod]
    [DataRow("archive,drafts")]
    [DataRow("archive;drafts")]
    [DataRow("archive drafts")]
    [DataRow("archive\t\r\ndrafts")]
    public void UsesConfiguredFolderNamesInsteadOfDefaultExclusions(string excludedFolders)
    {
        var archive = Directory.CreateDirectory(Path.Combine(_directory, "Archive"));
        File.WriteAllText(Path.Combine(archive.FullName, "archived.fbprj"), "{}");
        var drafts = Directory.CreateDirectory(Path.Combine(_directory, "Drafts"));
        File.WriteAllText(Path.Combine(drafts.FullName, "draft.fbprj"), "{}");
        var backups = Directory.CreateDirectory(Path.Combine(_directory, "_backups"));
        var working = Path.Combine(backups.FullName, "working.fbprj");
        File.WriteAllText(working, "{}");

        _options.GetOption(OptionsConstants.ProjectsExcludedFolders).PersistentValue = excludedFolders;

        CollectionAssert.AreEquivalent(new[] { working }, LocalProjectFiles.Enumerate(_directory).ToArray());
    }

    [TestMethod]
    public void EmptyExclusionsSurviveDefaultInitializationAndIncludeAllFolders()
    {
        var backups = Directory.CreateDirectory(Path.Combine(_directory, "_backups"));
        var working = Path.Combine(backups.FullName, "working.fbprj");
        File.WriteAllText(working, "{}");
        _options.GetOption(OptionsConstants.ProjectsExcludedFolders).PersistentValue = string.Empty;

        _options.InitDefaults(false);

        CollectionAssert.AreEquivalent(new[] { working }, LocalProjectFiles.Enumerate(_directory).ToArray());
    }
}

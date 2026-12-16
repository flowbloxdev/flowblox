using FlowBlox.Core.Constants;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Execution;

namespace FlowBloxTest.Models.Project
{
    [TestClass]
    [DoNotParallelize]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class FlowBloxInputFileCommandExecutorTests
    {
        private string _temporaryInputRoot = null!;
        private string _previousInputRoot = null!;

        [TestInitialize]
        public void Initialize()
        {
            _temporaryInputRoot = Path.Combine(Path.GetTempPath(), "FlowBloxInputFileTests", Guid.NewGuid().ToString("N"));
            var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir)
                ?? throw new AssertFailedException("Paths.InputDir option is missing.");
            _previousInputRoot = option.Value;
            option.Value = _temporaryInputRoot;
        }

        [TestCleanup]
        public void Cleanup()
        {
            var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir);
            if (option != null)
                option.Value = _previousInputRoot;

            if (Directory.Exists(_temporaryInputRoot))
                Directory.Delete(_temporaryInputRoot, recursive: true);
        }

        [TestMethod]
        public void Execute_EnsuresSelectedInputFileBeforeStartingCommand()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.CreateIfNotExists, "print('ready')");
            var project = CreateProject(inputFile);
            var targetPath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(project.ProjectInputDirectory, inputFile.RelativePath);

            Assert.IsFalse(Directory.Exists(project.ProjectInputDirectory));

            var result = FlowBloxInputFileCommandExecutor.Execute(project, inputFile);

            Assert.IsTrue(result.Success, result.ExceptionMessage + result.StandardError);
            Assert.IsTrue(File.Exists(targetPath));
            Assert.AreEqual("print('ready')", File.ReadAllText(targetPath));
            StringAssert.Contains(result.Command, targetPath);
            Assert.AreEqual(project.ProjectInputDirectory, result.WorkingDirectory);
        }

        [TestMethod]
        public void Execute_MissingPythonReturnsItsRegisteredSetupTarget()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.CreateIfNotExists, "print('ready')");
            var project = CreateProject(inputFile);
            var interpreter = Path.Combine(_temporaryInputRoot, "Missing Python", OperatingSystem.IsWindows() ? "python.exe" : "python3");
            inputFile.Command = $"\"{interpreter}\" \"$InputFile::Path\"";

            var exception = Assert.ThrowsExactly<ExecutionEnvironmentPrerequisiteException>(
                () => FlowBloxInputFileCommandExecutor.Execute(project, inputFile));
            var failure = ExecutionEnvironmentPrerequisiteFailure.FromException(exception).Single();

            Assert.AreEqual(typeof(PythonRuntime).FullName, failure.QuickStartTargetTypeName);
            Assert.AreEqual(typeof(PythonRuntime).Assembly.GetName().Name, failure.QuickStartTargetAssemblyName);
            Assert.AreEqual(interpreter, failure.Location);
        }

        [TestMethod]
        public void Execute_MissingUnrelatedCommandKeepsTheShellFailure()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.CreateIfNotExists, "example");
            var project = CreateProject(inputFile);
            inputFile.Command = "flowblox-nonexistent-startup-command \"$InputFile::Path\"";

            var result = FlowBloxInputFileCommandExecutor.Execute(project, inputFile);

            Assert.IsFalse(result.Success);
            Assert.AreNotEqual(0, result.ExitCode);
        }

        [TestMethod]
        public void EnsureInputFileExists_AppliesConfiguredSyncMode()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.CreateIfNotExists, "managed-v1");
            var project = CreateProject(inputFile);
            var targetPath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(project.ProjectInputDirectory, inputFile.RelativePath);

            FlowBloxInputFileHelper.EnsureInputFileExists(project, inputFile);
            File.WriteAllText(targetPath, "user-change");
            inputFile.ContentBytes = "managed-v2"u8.ToArray();

            FlowBloxInputFileHelper.EnsureInputFileExists(project, inputFile);
            Assert.AreEqual("user-change", File.ReadAllText(targetPath));

            inputFile.SyncMode = FlowBloxInputFileSyncMode.AlwaysOverwrite;
            FlowBloxInputFileHelper.EnsureInputFileExists(project, inputFile);
            Assert.AreEqual("managed-v2", File.ReadAllText(targetPath));
        }

        [TestMethod]
        public void PrepareInputDirectory_RespectsOverrideDirectoryAndPreservesUserChanges()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.CreateIfNotExists, "managed-v1");
            var project = CreateProject(inputFile);
            var overrideDirectory = Path.Combine(_temporaryInputRoot, "execution-override");
            var targetPath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(overrideDirectory, inputFile.RelativePath);

            FlowBloxInputFileHelper.PrepareInputDirectory(project, overrideDirectory);
            Assert.AreEqual("managed-v1", File.ReadAllText(targetPath));
            Assert.IsFalse(Directory.Exists(project.ProjectInputDirectory));

            File.WriteAllText(targetPath, "user-change");
            inputFile.ContentBytes = "managed-v2"u8.ToArray();
            FlowBloxInputFileHelper.PrepareInputDirectory(project, overrideDirectory);
            Assert.AreEqual("user-change", File.ReadAllText(targetPath));

            inputFile.SyncMode = FlowBloxInputFileSyncMode.AlwaysOverwrite;
            FlowBloxInputFileHelper.PrepareInputDirectory(project, overrideDirectory);
            Assert.AreEqual("managed-v2", File.ReadAllText(targetPath));
            Assert.IsFalse(Directory.Exists(project.ProjectInputDirectory));
        }

        [TestMethod]
        public void PrepareInputDirectory_LockedFileRetainsCauseAndDoesNotReplaceExistingContent()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.AlwaysOverwrite, "replacement");
            var project = CreateProject(inputFile);
            var target = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(project.ProjectInputDirectory, inputFile.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, "original");

            using (var locked = File.Open(target, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                var error = Assert.ThrowsExactly<FlowBlox.Core.Exceptions.InputFileMaterializationException>(
                    () => FlowBloxInputFileHelper.PrepareInputDirectory(project));
                Assert.IsInstanceOfType<IOException>(error.InnerException);
                Assert.AreEqual(project.ProjectInputDirectory, error.InputDirectory);
                Assert.AreEqual(inputFile.RelativePath, error.RelativePath);
                Assert.IsFalse(error.InnerException is FlowBlox.Core.Exceptions.InputFileMaterializationException);
            }
            Assert.AreEqual("original", File.ReadAllText(target));
        }

        [TestMethod]
        public void PrepareInputDirectory_ReadOnlyFileRetainsAccessDeniedCause()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.AlwaysOverwrite, "replacement");
            var project = CreateProject(inputFile);
            var target = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(project.ProjectInputDirectory, inputFile.RelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllText(target, "original");
            File.SetAttributes(target, FileAttributes.ReadOnly);
            try
            {
                var error = Assert.ThrowsExactly<FlowBlox.Core.Exceptions.InputFileMaterializationException>(
                    () => FlowBloxInputFileHelper.PrepareInputDirectory(project));
                Assert.IsInstanceOfType<UnauthorizedAccessException>(error.InnerException);
                Assert.AreEqual(project.ProjectInputDirectory, error.InputDirectory);
                Assert.AreEqual("original", File.ReadAllText(target));
            }
            finally
            {
                File.SetAttributes(target, FileAttributes.Normal);
            }
        }

        [TestMethod]
        public void InputFilePlaceholders_UseCanonicalDoubleColonSyntaxOnly()
        {
            var inputFile = CreateInputFile(FlowBloxInputFileSyncMode.CreateIfNotExists, "content");
            var project = CreateProject(inputFile);
            var targetPath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(project.ProjectInputDirectory, inputFile.RelativePath);

            var elements = project.GetInputFilePlaceholderElements(inputFile);
            CollectionAssert.AreEquivalent(
                new[] { "$InputFile::Path", "$InputFile::RelativePath" },
                elements.Select(x => x.Placeholder).ToArray());

            var unsupportedSingleColonPlaceholder = "$InputFile" + ":Path";
            var resolved = FlowBloxInputFileHelper.ReplaceInputFilePlaceholders(
                $"$InputFile::Path|$InputFile::RelativePath|{unsupportedSingleColonPlaceholder}",
                project,
                inputFile);

            Assert.AreEqual($"{targetPath}|scripts/model.py|{unsupportedSingleColonPlaceholder}", resolved);
        }

        private static FlowBloxProject CreateProject(FlowBloxInputFile inputFile) => new()
        {
            ProjectName = "Input File Command Test",
            InputFiles = [inputFile]
        };

        private static FlowBloxInputFile CreateInputFile(FlowBloxInputFileSyncMode syncMode, string content) => new()
        {
            RelativePath = "scripts/model.py",
            ContentBytes = System.Text.Encoding.UTF8.GetBytes(content),
            Command = "echo \"$InputFile::Path\"",
            SyncMode = syncMode
        };
    }
}

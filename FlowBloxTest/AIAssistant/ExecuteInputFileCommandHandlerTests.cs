using FlowBlox.Core.Constants;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Tools;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Util.Json;
using Newtonsoft.Json;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using Newtonsoft.Json.Linq;
using System.Text;

namespace FlowBloxTest.AIAssistant
{
    [TestClass]
    [DoNotParallelize]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public class ExecuteInputFileCommandHandlerTests
    {
        private string _temporaryInputRoot = null!;
        private string _previousInputRoot = null!;
        private FlowBloxProject? _previousProject;

        [TestInitialize]
        public void Initialize()
        {
            _temporaryInputRoot = Path.Combine(Path.GetTempPath(), "FlowBloxAiInputFileTests", Guid.NewGuid().ToString("N"));
            var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir)
                ?? throw new AssertFailedException("Paths.InputDir option is missing.");
            _previousInputRoot = option.Value;
            option.Value = _temporaryInputRoot;
            _previousProject = FlowBloxProjectManager.Instance.ActiveProject;
        }

        [TestCleanup]
        public void Cleanup()
        {
            FlowBloxProjectManager.Instance.ActiveProject = _previousProject;

            var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir);
            if (option != null)
                option.Value = _previousInputRoot;

            if (Directory.Exists(_temporaryInputRoot))
                Directory.Delete(_temporaryInputRoot, recursive: true);
        }

        [TestMethod]
        [DataRow(FlowBloxInputFileSyncMode.CreateIfNotExists, "user-edit")]
        [DataRow(FlowBloxInputFileSyncMode.AlwaysOverwrite, "managed-v2")]
        public async Task CreateOrUpdateInputFile_MaterializesNewContentAndRespectsSyncModeOnUpdate(
            FlowBloxInputFileSyncMode mode,
            string expectedContent)
        {
            var project = new FlowBloxProject { ProjectName = "Input synchronization test" };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var api = new DefaultToolApi();
            var request = new ToolRequest
            {
                ToolName = "CreateOrUpdateInputFile",
                Arguments = new JObject
                {
                    ["key"] = "templates/settings.txt",
                    ["generatedTemplate"] = new JObject { ["textContent"] = "managed-v1" },
                    ["syncMode"] = mode.ToString()
                }
            };
            var created = await api.ExecuteAsync(request, CancellationToken.None);
            Assert.IsTrue(created.Ok, created.Error);
            var target = Path.Combine(project.ProjectInputDirectory, "templates", "settings.txt");
            Assert.AreEqual("managed-v1", File.ReadAllText(target));

            File.WriteAllText(target, "user-edit");
            request.Arguments["generatedTemplate"]!["textContent"] = "managed-v2";
            var updated = await api.ExecuteAsync(request, CancellationToken.None);

            Assert.IsTrue(updated.Ok, updated.Error);
            Assert.AreEqual(expectedContent, File.ReadAllText(target));
            Assert.AreEqual("managed-v2", Encoding.UTF8.GetString(project.InputFiles.Single().ContentBytes));
        }

        [TestMethod]
        public async Task CreateInputFile_WriteFailureReturnsToolErrorWithTargetContext()
        {
            var project = new FlowBloxProject { ProjectName = "Input write failure" };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            Directory.CreateDirectory(project.ProjectInputDirectory);
            var blocker = Path.Combine(project.ProjectInputDirectory, "templates");
            File.WriteAllText(blocker, "occupied");

            var response = await new DefaultToolApi().ExecuteAsync(new ToolRequest
            {
                ToolName = "CreateOrUpdateInputFile",
                Arguments = new JObject
                {
                    ["key"] = "templates/settings.txt",
                    ["generatedTemplate"] = new JObject { ["textContent"] = "content" }
                }
            }, CancellationToken.None);

            Assert.IsFalse(response.Ok);
            StringAssert.Contains(response.Error, project.ProjectInputDirectory);
            StringAssert.Contains(response.Error, "templates/settings.txt");
            Assert.AreEqual("occupied", File.ReadAllText(blocker));
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task CreateInputFile_MaterializesDistributedPythonData(bool reference)
        {
            const string script = "export_mdeberta_v3_base_squad2_onnx.py";
            var project = new FlowBloxProject { ProjectName = "Distributed input file test" };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var arguments = new JObject { ["key"] = "scripts/provision.py" };
            if (reference)
                arguments["distributedScript"] = script;
            else
                arguments["copyFromDistributedData"] = new JObject { ["dataType"] = "python", ["fileName"] = script };
            var response = await new DefaultToolApi().ExecuteAsync(
                new ToolRequest
                {
                    ToolName = "CreateOrUpdateInputFile",
                    Arguments = arguments
                },
                CancellationToken.None);

            Assert.IsTrue(response.Ok, response.Error);
            var input = project.InputFiles.Single();
            Assert.AreEqual(reference ? script : null, input.DistributedScriptFileName);
            Assert.AreEqual(reference, input.ContentBase64 == null);
            StringAssert.Contains(File.ReadAllText(Path.Combine(project.ProjectInputDirectory, "scripts", "provision.py")), "DEFAULT_MODEL_ROOT");
        }

        [TestMethod]
        public async Task InheritInputFile_UsesLinkedContent_AndPreservesExistingLocalData()
        {
            Directory.CreateDirectory(_temporaryInputRoot);
            var sourcePath = Path.Combine(_temporaryInputRoot, "source.fbprj");
            var source = new FlowBloxProject
            {
                InputFiles = [new FlowBloxInputFile
                {
                    RelativePath = "templates/KnowledgeSources.xlsx",
                    ContentBytes = [1, 2, 3],
                    Command = "source-command",
                    ExecuteBeforeRuntime = true
                }]
            };
            File.WriteAllText(sourcePath, JsonConvert.SerializeObject(source, JsonSettings.ProjectExport()));
            var block = new ExecuteProjectFlowBlock { Name = "SearchSources", ProjectFile = sourcePath };
            var project = new FlowBloxProject { ProjectName = "Inherited template", FlowBlocks = [block] };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            Directory.CreateDirectory(project.ProjectInputDirectory);
            var targetPath = Path.Combine(project.ProjectInputDirectory, "ResearchSources.xlsx");
            File.WriteAllBytes(targetPath, [9]);
            var api = new DefaultToolApi();
            var response = await api.ExecuteAsync(new ToolRequest
            {
                ToolName = "CreateOrUpdateInputFile",
                Arguments = new JObject
                {
                    ["key"] = "ResearchSources.xlsx",
                    ["inheritFrom"] = new JObject
                    {
                        ["executeProject"] = "SearchSources",
                        ["inputFile"] = "templates/KnowledgeSources.xlsx"
                    }
                }
            }, CancellationToken.None);

            Assert.IsTrue(response.Ok, response.Error);
            var target = project.InputFiles.Single();
            Assert.IsTrue(target.IsInherited);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, target.ContentBytes);
            CollectionAssert.AreEqual(new byte[] { 9 }, File.ReadAllBytes(targetPath));
            Assert.IsFalse(target.ExecuteBeforeRuntime);
            Assert.IsTrue(string.IsNullOrEmpty(target.Command));
            File.Delete(targetPath);
            FlowBloxInputFileHelper.EnsureInputFileExists(project, target);
            CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, File.ReadAllBytes(targetPath));
            var metadata = await api.ExecuteAsync(new ToolRequest
            {
                ToolName = "GetInputFiles",
                Arguments = new JObject()
            }, CancellationToken.None);
            Assert.IsTrue(metadata.Ok, metadata.Error);
            Assert.AreEqual(3L, metadata.Result!["reusableInputFiles"]![0]!["inputFiles"]![0]!.Value<long>("sizeBytes"));
        }

        [TestMethod]
        public async Task InheritInputFile_RejectsAnUnlinkedProjectWithoutAddingATemplate()
        {
            var project = new FlowBloxProject { ProjectName = "Reject unlinked template" };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var response = await new DefaultToolApi().ExecuteAsync(new ToolRequest
            {
                ToolName = "CreateOrUpdateInputFile",
                Arguments = new JObject
                {
                    ["key"] = "source.xlsx",
                    ["inheritFrom"] = new JObject
                    {
                        ["executeProject"] = "NotLinked",
                        ["inputFile"] = "source.xlsx"
                    }
                }
            }, CancellationToken.None);
            Assert.IsFalse(response.Ok);
            Assert.IsEmpty(project.InputFiles);
        }

        [TestMethod]
        public async Task ExecuteInputFileCommand_MaterializesMissingScriptBeforeExecution()
        {
            var inputFile = new FlowBloxInputFile
            {
                RelativePath = "scripts/model.py",
                ContentBytes = Encoding.UTF8.GetBytes("print('ready')"),
                Command = "echo \"$InputFile::Path\"",
                SyncMode = FlowBloxInputFileSyncMode.CreateIfNotExists
            };
            var project = new FlowBloxProject
            {
                ProjectName = "AI Input File Command Test",
                InputFiles = [inputFile]
            };
            FlowBloxProjectManager.Instance.ActiveProject = project;
            var targetPath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(project.ProjectInputDirectory, inputFile.RelativePath);
            if (File.Exists(targetPath))
                File.Delete(targetPath);

            var api = new DefaultToolApi
            {
                ToolExecutionConfirmationCallback = _ => true
            };

            Assert.IsFalse(File.Exists(targetPath));

            var response = await api.ExecuteAsync(
                new ToolRequest
                {
                    ToolName = "ExecuteInputFileCommand",
                    Arguments = new JObject { ["key"] = inputFile.RelativePath }
                },
                CancellationToken.None);

            Assert.IsTrue(response.Ok, response.Error);
            Assert.IsTrue(File.Exists(targetPath));
            Assert.AreEqual("print('ready')", File.ReadAllText(targetPath));
            StringAssert.Contains(response.Result.Value<string>("command"), targetPath);
        }
    }
}

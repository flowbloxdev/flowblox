using FlowBlox.Core.Models.Project;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using Newtonsoft.Json.Linq;
using System.IO.Compression;
using System.Net;

namespace FlowBloxTest.Models.Project
{
    [TestClass]
    [TestCategory(FlowBloxTestCategories.UnitTest)]
    public sealed class FlowBloxProjectSaveTests
    {
        [TestMethod]
        [DataRow(false, false, null, false, DisplayName = "First local save")]
        [DataRow(false, true, null, false, DisplayName = "Save existing local file")]
        [DataRow(true, false, null, false, DisplayName = "Materialize working Project Space project")]
        [DataRow(true, false, 3, false, DisplayName = "Materialize pinned Project Space project")]
        [DataRow(true, true, 3, false, DisplayName = "Save existing pinned Project Space working file")]
        [DataRow(false, true, null, true, DisplayName = "Copy existing local project")]
        [DataRow(true, true, 3, true, DisplayName = "Copy pinned project and preserve original files")]
        [DataRow(true, false, null, true, DisplayName = "Copy Project Space project without a local file")]
        public void LocalSave_PreservesIdentityExceptForCopies(bool hasPs, bool hasFile, int? version, bool saveAs)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "Local save fixture",
                    ProjectSpaceGuid = hasPs ? "source-ps-guid" : null,
                    ProjectSpaceVersion = version,
                    ProjectSpaceEndpointUri = hasPs ? "https://source.flowblox.test/" : null
                };
                var sourceFile = Path.Combine(directory, "source.fbprj");
                if (hasFile)
                    project.Save(sourceFile);
                var originalFiles = Directory.GetFiles(directory).ToDictionary(path => path, File.ReadAllBytes);
                var originalGuid = project.ProjectGuid;
                var destination = hasFile && !saveAs ? sourceFile : Path.Combine(directory, "destination.fbprj");

                ProjectGuidChangedEventArgs? identityChange = null;
                project.ProjectGuidChanged += (_, args) => identityChange = args;

                project.Save(destination, generateNewProjectGuid: saveAs);

                var saved = FlowBloxProject.FromFile(destination);
                Assert.AreEqual(saveAs, saved.ProjectGuid != originalGuid);
                Assert.AreEqual(project.ProjectGuid, saved.ProjectGuid);
                Assert.AreEqual(hasPs && !saveAs ? "source-ps-guid" : null, saved.ProjectSpaceGuid);
                Assert.AreEqual(saveAs ? null : version, saved.ProjectSpaceVersion);
                Assert.AreEqual(hasPs && !saveAs ? "https://source.flowblox.test/" : null, saved.ProjectSpaceEndpointUri);
                Assert.AreEqual(saved.ProjectSpaceGuid, project.ProjectSpaceGuid);
                Assert.AreEqual(saved.ProjectSpaceVersion, project.ProjectSpaceVersion);
                Assert.AreEqual(saved.ProjectSpaceEndpointUri, project.ProjectSpaceEndpointUri);
                Assert.AreEqual(destination, project.ProjectFilePath);
                if (saveAs)
                {
                    Assert.IsNotNull(identityChange);
                    Assert.AreEqual(originalGuid, identityChange.OldProjectGuid);
                    Assert.AreEqual(saved.ProjectGuid, identityChange.NewProjectGuid);
                    foreach (var original in originalFiles)
                        CollectionAssert.AreEqual(original.Value, File.ReadAllBytes(original.Key));
                }
                else
                {
                    Assert.IsNull(identityChange);
                }
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        [DataRow(false, false, null, true, DisplayName = "Publish an unsaved project copy")]
        [DataRow(true, false, null, true, DisplayName = "Copy working Project Space project")]
        [DataRow(true, true, 3, true, DisplayName = "Copy pinned project and retain source files")]
        [DataRow(false, true, null, false, DisplayName = "Failed copy of a local project preserves its files")]
        [DataRow(true, true, 3, false, DisplayName = "Failed copy of pinned project preserves both identities")]
        public async Task PsSaveAs_DetachesOnlyOnSuccessAndPreservesSourceFiles(
            bool hasPs, bool hasFile, int? version, bool success)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "Project Space copy fixture",
                    ProjectSpaceGuid = hasPs ? "source-ps-guid" : null,
                    ProjectSpaceVersion = version,
                    ProjectSpaceEndpointUri = hasPs ? "https://source.flowblox.test/" : null
                };
                var file = Path.Combine(directory, "source.fbprj");
                if (hasFile)
                    project.Save(file);
                var originalFiles = Directory.GetFiles(directory).ToDictionary(path => path, File.ReadAllBytes);
                var originalGuid = project.ProjectGuid;
                var originalPath = project.ProjectFilePath;
                var api = new StubWebApiService(success ? HttpStatusCode.OK : HttpStatusCode.BadRequest);
                ProjectGuidChangedEventArgs? identityChange = null;
                project.ProjectGuidChanged += (_, args) => identityChange = args;

                var response = await project.SaveToProjectSpaceAsync("destination-ps-guid", "token", api,
                    generateNewProjectGuid: true, publication: new FbProjectChangeRequest { ExpectedRevision = 1 });

                Assert.AreEqual(success, response.Success);
                Assert.AreEqual(success, project.ProjectGuid != originalGuid);
                if (success)
                {
                    Assert.AreEqual(project.ProjectGuid, GetSerializedProjectGuid(api.LastRequestContent));
                    Assert.IsNotNull(identityChange);
                    Assert.AreEqual(originalGuid, identityChange.OldProjectGuid);
                    Assert.AreEqual(project.ProjectGuid, identityChange.NewProjectGuid);
                }
                else
                {
                    Assert.IsNull(identityChange);
                }
                Assert.AreEqual(success ? string.Empty : originalPath, project.ProjectFilePath);
                Assert.AreEqual(success ? "destination-ps-guid" : hasPs ? "source-ps-guid" : null, project.ProjectSpaceGuid);
                Assert.AreEqual(success ? null : version, project.ProjectSpaceVersion);
                Assert.AreEqual(success ? api.BaseUrl : hasPs ? "https://source.flowblox.test/" : null, project.ProjectSpaceEndpointUri);
                Assert.AreEqual(originalFiles.Count, Directory.GetFiles(directory).Length);
                foreach (var original in originalFiles)
                    CollectionAssert.AreEqual(original.Value, File.ReadAllBytes(original.Key));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void Save_PreservesAssistantMetadataInNestedStructure()
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            var file = Path.Combine(directory, "project.fbprj");
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "Project with summary",
                    AssistantMetadata = new AssistantMetadata
                    {
                        ShortDescription = "Compact capability summary."
                    }
                };

                project.Save(file);

                var json = JObject.Parse(File.ReadAllText(file));
                var metadata = json[nameof(FlowBloxProject.AssistantMetadata)]!;
                Assert.AreEqual(project.AssistantMetadata.ShortDescription, metadata.Value<string>(nameof(AssistantMetadata.ShortDescription)));
                Assert.IsNull(json["ShortDescription"]);
                var reloaded = FlowBloxProject.FromFile(file);
                Assert.AreEqual(project.AssistantMetadata.ShortDescription, reloaded.AssistantMetadata.ShortDescription);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void Save_WithNewProjectGuid_RestoresOriginalGuidWhenSaveFails()
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "Failed copy",
                    ProjectSpaceGuid = "original-project-space-guid",
                    ProjectSpaceVersion = 3,
                    ProjectSpaceEndpointUri = "https://flowblox.test/"
                };
                var originalGuid = project.ProjectGuid;
                var eventCount = 0;
                project.ProjectGuidChanged += (_, _) => eventCount++;

                Assert.ThrowsExactly<UnauthorizedAccessException>(() =>
                    project.Save(directory, generateNewProjectGuid: true));

                Assert.AreEqual(originalGuid, project.ProjectGuid);
                Assert.AreEqual("original-project-space-guid", project.ProjectSpaceGuid);
                Assert.AreEqual(3, project.ProjectSpaceVersion);
                Assert.AreEqual("https://flowblox.test/", project.ProjectSpaceEndpointUri);
                Assert.AreEqual(0, eventCount);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public async Task SaveToProjectSpace_WithoutNewProjectGuid_PreservesProjectGuid()
        {
            var project = new FlowBloxProject { ProjectName = "Original" };
            var originalGuid = project.ProjectGuid;
            var webApi = new StubWebApiService(HttpStatusCode.OK);

            var response = await project.SaveToProjectSpaceAsync(
                "project-space-guid",
                "token",
                webApi, publication: new FbProjectChangeRequest { ExpectedRevision = 1 });

            Assert.IsTrue(response.Success);
            Assert.AreEqual(originalGuid, project.ProjectGuid);
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task SaveToProjectSpace_LocalProject_SaveAsDetachesWhileUpdatePersists(bool saveAs)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var file = Path.Combine(directory, "project.fbprj");
                var project = new FlowBloxProject
                {
                    ProjectName = "Local project",
                    ProjectSpaceGuid = "original-project-space-guid",
                    ProjectSpaceEndpointUri = "https://original.flowblox.test/"
                };
                project.Save(file);
                var originalGuid = project.ProjectGuid;
                var originalFiles = Directory.GetFiles(directory).ToDictionary(path => path, File.ReadAllBytes);
                project.ProjectDescription = "Updated before upload";
                var webApi = new StubWebApiService(HttpStatusCode.OK);

                var response = await project.SaveToProjectSpaceAsync(
                    "new-project-space-guid", "token", webApi, generateNewProjectGuid: saveAs, publication: new FbProjectChangeRequest { ExpectedRevision = 1 });

                Assert.IsTrue(response.Success);
                var reloaded = FlowBloxProject.FromFile(file);
                Assert.AreEqual("new-project-space-guid", project.ProjectSpaceGuid);
                Assert.AreEqual(webApi.BaseUrl, project.ProjectSpaceEndpointUri);
                Assert.AreEqual(GetSerializedProjectGuid(webApi.LastRequestContent), project.ProjectGuid);
                Assert.AreEqual(saveAs, originalGuid != project.ProjectGuid);
                if (saveAs)
                {
                    Assert.AreEqual(string.Empty, project.ProjectFilePath);
                    Assert.AreEqual(originalFiles.Count, Directory.GetFiles(directory).Length);
                    foreach (var original in originalFiles)
                        CollectionAssert.AreEqual(original.Value, File.ReadAllBytes(original.Key));
                    Assert.AreEqual(originalGuid, reloaded.ProjectGuid);
                    Assert.AreEqual("original-project-space-guid", reloaded.ProjectSpaceGuid);
                }
                else
                {
                    Assert.AreEqual(file, project.ProjectFilePath);
                    Assert.AreEqual("new-project-space-guid", reloaded.ProjectSpaceGuid);
                    Assert.AreEqual(webApi.BaseUrl, reloaded.ProjectSpaceEndpointUri);
                    Assert.AreEqual("Updated before upload", reloaded.ProjectDescription);
                    Assert.AreEqual(project.ProjectGuid, reloaded.ProjectGuid);
                }
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task SaveToProjectSpace_FailedUpload_DoesNotWriteLocalProjectOrSidecars(bool saveAs)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var file = Path.Combine(directory, "project.fbprj");
                var project = new FlowBloxProject
                {
                    ProjectName = "Local project",
                    ProjectSpaceGuid = "existing-project-space-guid"
                };
                project.Save(file);
                var originalFiles = Directory.GetFiles(directory)
                    .ToDictionary(path => path, File.ReadAllBytes);
                project.ProjectDescription = "Unsaved changes";

                var response = await project.SaveToProjectSpaceAsync(
                    "new-project-space-guid", "token", new StubWebApiService(HttpStatusCode.BadRequest),
                    generateNewProjectGuid: saveAs, publication: new FbProjectChangeRequest { ExpectedRevision = 1 });

                Assert.IsFalse(response.Success);
                Assert.AreEqual(file, project.ProjectFilePath);
                foreach (var original in originalFiles)
                    CollectionAssert.AreEqual(original.Value, File.ReadAllBytes(original.Key));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        private static Guid GetSerializedProjectGuid(string requestContent)
        {
            var contentBase64 = JObject.Parse(requestContent).Value<string>("ContentBase64");
            using var zipStream = new MemoryStream(Convert.FromBase64String(contentBase64!));
            using var archive = new ZipArchive(zipStream, ZipArchiveMode.Read);
            using var reader = new StreamReader(archive.GetEntry("project_file.json")!.Open());
            var projectJson = JObject.Parse(reader.ReadToEnd());
            return Guid.Parse(projectJson.Value<string>(nameof(FlowBloxProject.ProjectGuid))!);
        }

        private sealed class StubWebApiService : FlowBloxWebApiService
        {
            private readonly StubHttpMessageHandler _handler;

            public StubWebApiService(HttpStatusCode statusCode)
                : base("https://flowblox.test/")
            {
                _handler = new StubHttpMessageHandler(statusCode);
                _httpClient = new HttpClient(_handler);
                _uploadClient = _httpClient;
            }

            public string LastRequestContent => _handler.LastRequestContent;
        }

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly HttpStatusCode _statusCode;

            public StubHttpMessageHandler(HttpStatusCode statusCode)
            {
                _statusCode = statusCode;
            }

            public string LastRequestContent { get; private set; }

            protected override async Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                LastRequestContent = await request.Content!.ReadAsStringAsync(cancellationToken);
                return new HttpResponseMessage(_statusCode)
                {
                    Content = new StringContent("{\"error\":\"Test failure\"}")
                };
            }
        }
    }
}

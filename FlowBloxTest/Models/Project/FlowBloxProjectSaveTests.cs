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
        [DataRow(false, false, null, false)]
        [DataRow(false, false, null, true)]
        [DataRow(false, true, null, false)]
        [DataRow(false, true, null, true)]
        [DataRow(true, false, null, false)]
        [DataRow(true, false, null, true)]
        [DataRow(true, true, null, false)]
        [DataRow(true, true, null, true)]
        [DataRow(true, false, 3, false)]
        [DataRow(true, false, 3, true)]
        [DataRow(true, true, 3, false)]
        [DataRow(true, true, 3, true)]
        public void LocalSave_AllOrigins_FollowIdentityAndBindingRules(bool hasPs, bool hasFile, int? version, bool saveAs)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "Save matrix",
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

                project.Save(destination, generateNewProjectGuid: saveAs);

                var saved = FlowBloxProject.FromFile(destination);
                Assert.AreEqual(saveAs, saved.ProjectGuid != originalGuid);
                Assert.AreEqual(project.ProjectGuid, saved.ProjectGuid);
                Assert.AreEqual(hasPs && !saveAs ? "source-ps-guid" : null, saved.ProjectSpaceGuid);
                Assert.AreEqual(saveAs ? null : version, saved.ProjectSpaceVersion);
                Assert.AreEqual(hasPs && !saveAs ? "https://source.flowblox.test/" : null, saved.ProjectSpaceEndpointUri);
                Assert.AreEqual(destination, project.ProjectFilePath);
                if (saveAs)
                {
                    foreach (var original in originalFiles)
                        CollectionAssert.AreEqual(original.Value, File.ReadAllBytes(original.Key));
                }
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        [DataRow(false, false, null, true)]
        [DataRow(false, true, null, true)]
        [DataRow(true, false, null, true)]
        [DataRow(true, true, null, true)]
        [DataRow(true, false, 3, true)]
        [DataRow(true, true, 3, true)]
        [DataRow(false, false, null, false)]
        [DataRow(false, true, null, false)]
        [DataRow(true, false, null, false)]
        [DataRow(true, true, null, false)]
        [DataRow(true, false, 3, false)]
        [DataRow(true, true, 3, false)]
        public async Task PsSaveAs_AllOrigins_PreserveSourceFilesAndDetachOnlyOnSuccess(
            bool hasPs, bool hasFile, int? version, bool success)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "PS Save As matrix",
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
                var response = await project.SaveToProjectSpaceAsync("destination-ps-guid", "token", api,
                    generateNewProjectGuid: true, publication: new FbProjectChangeRequest { ExpectedRevision = 1 });

                Assert.AreEqual(success, response.Success);
                Assert.AreEqual(success, project.ProjectGuid != originalGuid);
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
        public void Save_WithNewProjectGuid_UpdatesProjectAndSerializedGuid()
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            var file = Path.Combine(directory, "copy.fbprj");
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject { ProjectName = "Copy" };
                var originalGuid = project.ProjectGuid;
                ProjectGuidChangedEventArgs eventArgs = null;
                project.ProjectGuidChanged += (_, e) => eventArgs = e;

                project.Save(file, generateNewProjectGuid: true);

                var serializedGuid = Guid.Parse(
                    JObject.Parse(File.ReadAllText(file)).Value<string>(nameof(FlowBloxProject.ProjectGuid))!);
                Assert.AreNotEqual(originalGuid, project.ProjectGuid);
                Assert.AreEqual(project.ProjectGuid, serializedGuid);
                Assert.IsNotNull(eventArgs);
                Assert.AreEqual(originalGuid, eventArgs.OldProjectGuid);
                Assert.AreEqual(project.ProjectGuid, eventArgs.NewProjectGuid);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void Save_WithoutNewProjectGuid_PreservesProjectGuid()
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            var file = Path.Combine(directory, "project.fbprj");
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject { ProjectName = "Original" };
                var originalGuid = project.ProjectGuid;

                project.Save(file);

                Assert.AreEqual(originalGuid, project.ProjectGuid);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow(3)]
        public void Save_ProjectSpaceProjectLocally_PreservesBothProjectIdentities(int? version)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            var file = Path.Combine(directory, "materialized.fbprj");
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "Project Space project",
                    ProjectSpaceGuid = "project-space-guid",
                    ProjectSpaceVersion = version,
                    ProjectSpaceEndpointUri = "https://flowblox.test/"
                };
                var originalGuid = project.ProjectGuid;

                project.Save(file);

                Assert.AreEqual(originalGuid, project.ProjectGuid);
                Assert.AreEqual("project-space-guid", project.ProjectSpaceGuid);
                var reloaded = FlowBloxProject.FromFile(file);
                Assert.AreEqual(originalGuid, reloaded.ProjectGuid);
                Assert.AreEqual("project-space-guid", reloaded.ProjectSpaceGuid);
                Assert.AreEqual(version, reloaded.ProjectSpaceVersion);
                Assert.AreEqual("https://flowblox.test/", reloaded.ProjectSpaceEndpointUri);
            }
            finally
            {
                if (Directory.Exists(directory))
                    Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        [DataRow(null)]
        [DataRow(3)]
        public void SaveAs_ProjectSpaceProject_DetachesCopyAndPreservesOriginal(int? version)
        {
            var directory = Path.Combine(Path.GetTempPath(), "FlowBloxTest", Guid.NewGuid().ToString("N"));
            var originalFile = Path.Combine(directory, "materialized.fbprj");
            var copyFile = Path.Combine(directory, "copy.fbprj");
            Directory.CreateDirectory(directory);
            try
            {
                var project = new FlowBloxProject
                {
                    ProjectName = "Project Space project",
                    ProjectSpaceGuid = "project-space-guid",
                    ProjectSpaceVersion = version,
                    ProjectSpaceEndpointUri = "https://flowblox.test/"
                };
                project.Save(originalFile);
                var originalGuid = project.ProjectGuid;
                var originalSidecar = File.ReadAllBytes(Path.ChangeExtension(originalFile, ".fblocaldata"));

                project.Save(copyFile, generateNewProjectGuid: true);

                Assert.AreNotEqual(originalGuid, project.ProjectGuid);
                Assert.IsNull(project.ProjectSpaceGuid);
                Assert.IsNull(project.ProjectSpaceVersion);
                Assert.IsNull(project.ProjectSpaceEndpointUri);
                var copy = FlowBloxProject.FromFile(copyFile);
                Assert.AreEqual(project.ProjectGuid, copy.ProjectGuid);
                Assert.IsNull(copy.ProjectSpaceGuid);
                Assert.IsNull(copy.ProjectSpaceVersion);
                Assert.IsNull(copy.ProjectSpaceEndpointUri);
                CollectionAssert.AreEqual(originalSidecar, File.ReadAllBytes(Path.ChangeExtension(originalFile, ".fblocaldata")));
                var original = FlowBloxProject.FromFile(originalFile);
                Assert.AreEqual(originalGuid, original.ProjectGuid);
                Assert.AreEqual("project-space-guid", original.ProjectSpaceGuid);
                Assert.AreEqual(version, original.ProjectSpaceVersion);
                Assert.AreEqual("https://flowblox.test/", original.ProjectSpaceEndpointUri);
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
        public async Task SaveToProjectSpace_WithNewProjectGuid_UpdatesProjectAndSerializedGuid()
        {
            var project = new FlowBloxProject
            {
                ProjectName = "Copy",
                ProjectSpaceGuid = "original-project-space-guid",
                ProjectSpaceVersion = 3,
                ProjectSpaceEndpointUri = "https://original.flowblox.test/"
            };
            var originalGuid = project.ProjectGuid;
            var webApi = new StubWebApiService(HttpStatusCode.OK);
            ProjectGuidChangedEventArgs eventArgs = null;
            project.ProjectGuidChanged += (_, e) => eventArgs = e;

            var response = await project.SaveToProjectSpaceAsync(
                "project-space-guid",
                "token",
                webApi,
                generateNewProjectGuid: true, publication: new FbProjectChangeRequest { ExpectedRevision = 1 });

            Assert.IsTrue(response.Success);
            Assert.AreNotEqual(originalGuid, project.ProjectGuid);
            Assert.AreEqual("project-space-guid", project.ProjectSpaceGuid);
            Assert.IsNull(project.ProjectSpaceVersion);
            Assert.AreEqual(webApi.BaseUrl, project.ProjectSpaceEndpointUri);
            Assert.AreEqual(project.ProjectGuid, GetSerializedProjectGuid(webApi.LastRequestContent));
            Assert.IsNotNull(eventArgs);
            Assert.AreEqual(originalGuid, eventArgs.OldProjectGuid);
            Assert.AreEqual(project.ProjectGuid, eventArgs.NewProjectGuid);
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
        public async Task SaveToProjectSpace_WithNewProjectGuid_RestoresOriginalGuidWhenUploadFails()
        {
            var project = new FlowBloxProject
            {
                ProjectName = "Failed copy",
                ProjectSpaceGuid = "original-project-space-guid",
                ProjectSpaceVersion = 3,
                ProjectSpaceEndpointUri = "https://original.flowblox.test/"
            };
            var originalGuid = project.ProjectGuid;
            var webApi = new StubWebApiService(HttpStatusCode.BadRequest);
            var eventCount = 0;
            project.ProjectGuidChanged += (_, _) => eventCount++;

            var response = await project.SaveToProjectSpaceAsync(
                "project-space-guid",
                "token",
                webApi,
                generateNewProjectGuid: true, publication: new FbProjectChangeRequest { ExpectedRevision = 1 });

            Assert.IsFalse(response.Success);
            Assert.AreEqual(originalGuid, project.ProjectGuid);
            Assert.AreEqual("original-project-space-guid", project.ProjectSpaceGuid);
            Assert.AreEqual(3, project.ProjectSpaceVersion);
            Assert.AreEqual("https://original.flowblox.test/", project.ProjectSpaceEndpointUri);
            Assert.AreEqual(0, eventCount);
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

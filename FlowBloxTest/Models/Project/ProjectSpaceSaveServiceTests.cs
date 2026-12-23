using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Projects;
using FlowBloxTest.FlowBlocks.Knowledge;

namespace FlowBloxTest.Models.Project;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ProjectSpaceSaveServiceTests
{
    [TestMethod]
    public async Task CreationUploadsContentAndBindsTheLocalCopyWhileAConflictingUpdateRetainsItsCheckpoint()
    {
        var guid = Guid.NewGuid().ToString("N");
        using var server = new KnowledgeHttpServer(request => request.Method == "POST"
            ? new KnowledgeHttpResponse { Body = $$"""{"ProjectGuid":"{{guid}}","Revision":3}""" }
            : new KnowledgeHttpResponse { Status = 409, Body = """{"errorCode":"PROJECT_REVISION_CONFLICT","Revision":4}""" });
        var directory = Directory.CreateTempSubdirectory("FlowBloxPublish");
        try
        {
            var file = Path.Combine(directory.FullName, "flow.fbprj");
            var project = new FlowBloxProject { ProjectName = "Local function", ProjectDescription = "Saved description" };
            project.Save(file);
            var save = new ProjectSpaceSaveService(new FlowBloxWebApiService(server.BaseUrl), "test-token");

            var created = await save.CreateAsync(project, new FbProjectCreateRequest
            {
                Name = project.ProjectName,
                Description = project.ProjectDescription,
                Classification = FbProjectClassification.Function
            });
            var saved = FlowBloxProject.FromFile(file);
            Assert.IsTrue(created.Success);
            Assert.AreEqual(guid, saved.ProjectSpaceGuid);
            Assert.AreEqual(3L, saved.State.BaselineRevision);
            Assert.HasCount(1, server.Requests);
            Assert.IsFalse(string.IsNullOrWhiteSpace(server.Requests[0].Json.Value<string>("ContentBase64")));

            project.ProjectDescription = "Unpublished edit";
            var conflict = await save.UpdateAsync(project, guid);

            Assert.IsFalse(conflict.Success);
            Assert.AreEqual("PROJECT_REVISION_CONFLICT", conflict.ErrorCode);
            Assert.AreEqual(3L, server.Requests[1].Json.Value<long>("ExpectedRevision"));
            Assert.AreEqual(3L, project.State.BaselineRevision);
            Assert.AreEqual("Saved description", FlowBloxProject.FromFile(file).ProjectDescription);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }
}

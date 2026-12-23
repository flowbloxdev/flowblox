using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Tools;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.AIAssistant;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class ToolNameResolverTests
{
    [TestMethod]
    [DataRow("getexternalproject")]
    [DataRow("FlowBloxAIToolApi-GetExternalProject")]
    [DataRow("mcp__FlowBlox__GetExternalProject")]
    [DataRow("ai__FlowBlox__getexternalproject")]
    [DataRow("FlowBlox.Tools.GetExternalProject")]
    [DataRow("FlowBlox::GetExternalProject")]
    [DataRow("FlowBlox/GetExternalProject")]
    [DataRow("namespace_ExternalProject")]
    public void Resolve_UsesOrderedNameStrategies(string requestedName)
    {
        var resolver = new ToolNameResolver(["GetExternalProject", "GetSkillProjects"]);

        Assert.AreEqual("GetExternalProject", resolver.Resolve(requestedName));
    }

    [TestMethod]
    [DataRow("mcp__jira__create_issue", "create_issue")]
    [DataRow("mcp__db__mssql.columnDiscovery", "mssql.columnDiscovery")]
    public void Resolve_PreservesSeparatorsInsideRegisteredNames(string requestedName, string expectedName)
    {
        var resolver = new ToolNameResolver(["create_issue", "issue", "mssql.columnDiscovery", "columnDiscovery"]);

        Assert.AreEqual(expectedName, resolver.Resolve(requestedName));
    }

    [TestMethod]
    public void Resolve_RejectsAmbiguousPartialNames()
    {
        var resolver = new ToolNameResolver(["GetExternalProject", "ExecuteExternalProject"]);

        var error = Assert.ThrowsExactly<InvalidOperationException>(() => resolver.Resolve("mcp__ExternalProject"));

        StringAssert.Contains(error.Message, "Ambiguous tool");
        StringAssert.Contains(error.Message, "exact name");
        Assert.AreEqual("GetExternalProject", resolver.Resolve("GetExternalProject"));
        Assert.IsNull(resolver.Resolve("mcp__UnknownTool"));
        Assert.IsNull(resolver.Resolve("mcp__"));
    }

    [TestMethod]
    public void Resolve_PrefersExactNameOverCaseInsensitiveMatches()
    {
        var resolver = new ToolNameResolver(["Tool", "TOOL"]);

        Assert.AreEqual("Tool", resolver.Resolve("Tool"));
        Assert.ThrowsExactly<InvalidOperationException>(() => resolver.Resolve("tool"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Execute_ResolvesNamesBeforeApprovalIncludingBatchChildren(bool inBatch)
    {
        ToolRequest? confirmation = null;
        var api = new DefaultToolApi
        {
            ToolExecutionConfirmationCallback = request =>
            {
                confirmation = request;
                return false;
            }
        };
        var request = new ToolRequest
        {
            ToolName = "mcp__FlowBlox__executeinputfilecommand",
            Arguments = new JObject { ["key"] = "unused" }
        };
        if (inBatch)
        {
            request = new ToolRequest
            {
                ToolName = "flowblox-BatchExecuteToolRequests",
                Arguments = new JObject
                {
                    ["requests"] = new JArray(new JObject
                    {
                        ["toolName"] = request.ToolName,
                        ["arguments"] = request.Arguments
                    })
                }
            };
        }

        var response = await api.ExecuteAsync(request, CancellationToken.None);

        Assert.IsFalse(response.Ok);
        Assert.IsNotNull(confirmation);
        Assert.AreEqual("ExecuteInputFileCommand", confirmation.ToolName);
        Assert.AreEqual("unused", confirmation.Arguments.Value<string>("key"));
        var result = inBatch ? response.Result["batchResults"]![0]!["result"]! : response.Result;
        Assert.IsTrue(result.Value<bool>("cancelledByUser"));
    }

    [TestMethod]
    public async Task Execute_RejectsQualifiedNestedBatchAndUnknownNames()
    {
        var api = new DefaultToolApi();
        var response = await api.ExecuteAsync(new ToolRequest
        {
            ToolName = "BatchExecuteToolRequests",
            Arguments = new JObject
            {
                ["requests"] = new JArray(new JObject
                {
                    ["toolName"] = "mcp__FlowBlox__BatchExecuteToolRequests",
                    ["arguments"] = new JObject()
                })
            }
        }, CancellationToken.None);

        Assert.IsFalse(response.Ok);
        Assert.AreEqual("Nested batch not supported.", response.Result["batchResults"]![0]!.Value<string>("error"));

        var unknown = await api.ExecuteAsync(new ToolRequest { ToolName = "mcp__UnknownTool" }, CancellationToken.None);
        Assert.AreEqual("Tool 'mcp__UnknownTool' is not registered.", unknown.Error);
    }
}

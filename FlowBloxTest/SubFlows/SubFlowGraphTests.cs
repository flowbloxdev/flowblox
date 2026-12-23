using FlowBlox.Core.Util.Projects.SubFlows;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.SubFlows;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.SubFlows;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class SubFlowGraphTests
{
    [TestMethod]
    [DataRow(ProjectSpaceVersionSource.LatestStableOrWorking, null, null, ProjectSpaceWorkingCopyMode.Remote, true)]
    [DataRow(ProjectSpaceVersionSource.Working, null, null, ProjectSpaceWorkingCopyMode.Remote, true)]
    [DataRow(ProjectSpaceVersionSource.Working, null, null, ProjectSpaceWorkingCopyMode.PreferLocal, false)]
    [DataRow(ProjectSpaceVersionSource.Manual, 3, 3, ProjectSpaceWorkingCopyMode.Remote, true)]
    [DataRow(ProjectSpaceVersionSource.Manual, 3, 4, ProjectSpaceWorkingCopyMode.Remote, false)]
    public void VersionSelection_RemovesOnlyAnOverrideMatchingTheFlow(
        ProjectSpaceVersionSource source,
        int? configuredVersion,
        int? selectedVersion,
        ProjectSpaceWorkingCopyMode mode,
        bool restoresDefault)
    {
        var existing = new ProjectSpaceDependencyOverride
        {
            Source = ProjectSpaceVersionSource.Working,
            WorkingCopyMode = ProjectSpaceWorkingCopyMode.PreferLocal
        };
        var reference = new SubFlowReference
        {
            ProjectGuid = Guid.NewGuid().ToString("N"),
            CallerGuid = Guid.NewGuid(),
            BlockName = "Call",
            Endpoint = "https://project-space.example.test",
            VersionSource = source,
            Version = configuredVersion,
            Override = existing
        };
        var key = reference.OverrideKey!;
        var overrides = new Dictionary<string, ProjectSpaceDependencyOverride> { [key] = existing };
        var row = new SubFlowVersionRow(new(), new(), reference, string.Empty, true, null,
            (changedRow, selection) => changedRow.ApplySelection(overrides, selection));
        var selected = new ProjectSpaceDependencyOverride { Source = source, Version = selectedVersion, WorkingCopyMode = mode };

        row.Selected = selected;

        if (restoresDefault)
        {
            Assert.IsFalse(overrides.ContainsKey(key));
            Assert.IsNull(row.Selected);
            Assert.AreEqual(default, row.SelectionStatus.Icon);
        }
        else
        {
            Assert.AreSame(selected, overrides[key]);
            Assert.AreSame(selected, row.Selected);
            Assert.AreNotEqual(default, row.SelectionStatus.Icon);
        }
    }

    [TestMethod]
    public void DefinitionReader_PreservesDistinctCallsAndTheirVersionSettings()
    {
        var owner = Guid.NewGuid();
        var child = Guid.NewGuid();
        var definition = JObject.Parse($$"""
        {
          "ProjectGuid": "{{owner}}",
          "ManagedObjects": [
            { "$id": "12", "$type": "FlowBlox.Core.Models.FlowBlocks.ExecuteProjectFlowBlock, FlowBlox.Core",
              "Name": "Pinned", "ProjectSpaceGuid": "{{child}}", "ProjectSpaceVersion": 3 }
          ],
          "FlowBlocks": { "$values": [
            { "$ref": "12" },
            { "$type": "FlowBlox.Core.Models.FlowBlocks.ExecuteProjectFlowBlock, FlowBlox.Core",
              "Name": "Working", "ProjectSpaceGuid": "{{child}}", "ProjectSpaceVersion": 3, "VersionSource": "Working" }
          ] }
        }
        """);

        var calls = SubFlowDefinitionReader.ReadReferences(definition, null, "https://project-space.example.test", null);
        Assert.HasCount(2, calls);
        Assert.AreEqual(ProjectSpaceVersionSource.Manual, calls[0].VersionSource);
        Assert.AreEqual(3, calls[0].Version);
        Assert.AreEqual(ProjectSpaceVersionSource.Working, calls[1].VersionSource);
        Assert.IsNull(calls[1].Version);
        Assert.AreNotEqual(calls[0].OverrideKey, calls[1].OverrideKey);
        Assert.AreNotEqual(calls[0].Key, calls[1].Key);
    }
    [TestMethod]
    public async Task Builder_LoadsSharedDependencyOnceAndKeepsCycleEdges()
    {
        var root = Project("root", "left", "right");
        var projects = new[] { Project("left", "shared"), Project("right", "shared"), Project("shared", "root") }
            .ToDictionary(project => project.Reference.Key);
        var loaded = new List<string>();
        var builder = new SubFlowGraphBuilder(reference =>
        {
            loaded.Add(reference.Key);
            return Task.FromResult(projects[reference.Key]);
        });

        var graph = await builder.BuildAsync(root, 50, 5);

        Assert.AreEqual(4, graph.Nodes.Count);
        Assert.AreEqual(5, graph.Edges.Count);
        Assert.AreEqual(3, loaded.Count);
        Assert.AreEqual(1, loaded.Count(key => key == Reference("shared").Key));
        Assert.IsFalse(graph.IsTruncated);
        Assert.AreEqual(2, graph.Nodes.Single(node => node.Project.Name == "shared").Depth);
    }

    [TestMethod]
    public async Task Builder_KeepsSeparateCallsToTheSameWorkingCopyAndReportsOverridesOutsideTheTree()
    {
        var caller = Guid.NewGuid();
        var target = Guid.NewGuid().ToString("N");
        var workingOverride = new ProjectSpaceDependencyOverride
        {
            Source = ProjectSpaceVersionSource.Working,
            WorkingCopyMode = ProjectSpaceWorkingCopyMode.PreferLocal,
            LocalWorkingFile = "working.fbprj"
        };
        var calls = new[] { "First", "Second" }.Select(name => new SubFlowReference
        {
            CallerGuid = caller,
            BlockName = name,
            ProjectGuid = target,
            Endpoint = "https://project-space.example.test",
            VersionSource = ProjectSpaceVersionSource.LatestStableOrWorking,
            Override = workingOverride
        }).ToArray();
        var root = new SubFlowProject { Reference = Reference("root"), Children = calls };
        var nested = Reference("only-in-working");
        var builder = new SubFlowGraphBuilder(reference => Task.FromResult(new SubFlowProject
        {
            Reference = reference,
            Children = reference.Override == workingOverride ? [nested] : []
        }));

        var graph = await builder.BuildAsync(root, 10, 5, [calls[0].OverrideKey!, calls[1].OverrideKey!, "inactive"]);

        Assert.HasCount(3, graph.Nodes);
        Assert.HasCount(2, graph.Edges.Where(edge => edge.ParentKey == root.Reference.Key));
        Assert.IsTrue(graph.Edges.Any(edge => edge.Call == calls[1]));
        Assert.IsTrue(graph.Nodes.Any(node => node.Project.Reference == nested));
        CollectionAssert.AreEqual(new[] { "inactive" }, graph.UnmatchedOverrideKeys.ToArray());
    }

    [TestMethod]
    public async Task Builder_DoesNotLoadBeyondProjectLimit()
    {
        var loaded = new List<string>();
        var builder = new SubFlowGraphBuilder(reference =>
        {
            loaded.Add(reference.Key);
            return Task.FromResult(Project(reference.DynamicName));
        });

        var graph = await builder.BuildAsync(Project("root", "a", "b", "c"), 2, 5);

        Assert.AreEqual(3, graph.Nodes.Count);
        Assert.AreEqual(2, loaded.Count);
        Assert.IsTrue(graph.IsTruncated);
    }

    [TestMethod]
    public async Task Builder_DoesNotLoadBeyondDepthLimit()
    {
        var loaded = new List<string>();
        var builder = new SubFlowGraphBuilder(reference =>
        {
            loaded.Add(reference.DynamicName);
            return Task.FromResult(Project(reference.DynamicName, "grandchild"));
        });

        var graph = await builder.BuildAsync(Project("root", "child"), 50, 1);

        CollectionAssert.AreEqual(new[] { "child" }, loaded);
        Assert.AreEqual(2, graph.Nodes.Count);
        Assert.IsTrue(graph.IsTruncated);
    }

    [TestMethod]
    public async Task Cache_CoalescesConcurrentLoadsAndReloadReplacesSnapshot()
    {
        var cache = new SubFlowGraphCache();
        var pending = new TaskCompletionSource<SubFlowGraph>();
        var loads = 0;
        Func<Task<SubFlowGraph>> load = () =>
        {
            loads++;
            return pending.Task;
        };
        var first = cache.GetAsync("root", load);
        var second = cache.GetAsync("root", load);
        var original = new SubFlowGraph();
        pending.SetResult(original);

        Assert.AreSame(original, await first);
        Assert.AreSame(original, await second);
        Assert.AreEqual(1, loads);
        var replacement = new SubFlowGraph();
        Assert.AreSame(replacement, await cache.GetAsync("root", () => Task.FromResult(replacement), reload: true));
        Assert.AreSame(replacement, await cache.GetAsync("root", () => throw new AssertFailedException("Cached graph should be reused")));
    }

    [TestMethod]
    public async Task Cache_FailedLoadDoesNotPoisonNextAttempt()
    {
        var cache = new SubFlowGraphCache();
        await Assert.ThrowsAsync<IOException>(() => cache.GetAsync("root", () => Task.FromException<SubFlowGraph>(new IOException("fixture"))));
        var graph = new SubFlowGraph();

        Assert.AreSame(graph, await cache.GetAsync("root", () => Task.FromResult(graph)));
    }

    [TestMethod]
    public async Task Cache_OldFailureDoesNotRemoveReloadedSnapshot()
    {
        var cache = new SubFlowGraphCache();
        var pending = new TaskCompletionSource<SubFlowGraph>();
        var obsolete = cache.GetAsync("root", () => pending.Task);
        var replacement = new SubFlowGraph();
        await cache.GetAsync("root", () => Task.FromResult(replacement), reload: true);
        pending.SetException(new IOException("obsolete"));
        await Assert.ThrowsAsync<IOException>(() => obsolete);

        Assert.AreSame(replacement, await cache.GetAsync("root", () => throw new AssertFailedException("Reloaded snapshot was removed")));
    }

    private static SubFlowReference Reference(string name) => new() { DynamicName = name };

    private static SubFlowProject Project(string name, params string[] children) => new()
    {
        Reference = Reference(name),
        Name = name,
        Children = children.Select(Reference).ToList()
    };
}

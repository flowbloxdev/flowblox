using FlowBlox.UICore.SubFlows;

namespace FlowBloxTest.SubFlows;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class SubFlowGraphTests
{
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

using System.Collections.Concurrent;

namespace FlowBlox.Core.Util.Projects.SubFlows;

public sealed class SubFlowGraphCache
{
    public static SubFlowGraphCache Instance { get; } = new();
    private readonly ConcurrentDictionary<string, Lazy<Task<SubFlowGraph>>> _graphs = new();

    public void InvalidateLocalProject(string file)
    {
        var prefix = new SubFlowReference { FilePath = file }.Key + "|saved|";
        foreach (var key in _graphs.Keys.Where(key => key.StartsWith(prefix, StringComparison.Ordinal)))
            _graphs.TryRemove(key, out _);
    }

    public async Task<SubFlowGraph> GetAsync(string key, Func<Task<SubFlowGraph>> load, bool reload = false)
    {
        if (reload)
            _graphs.TryRemove(key, out _);

        var entry = _graphs.GetOrAdd(key, _ => new Lazy<Task<SubFlowGraph>>(load));
        try
        {
            return await entry.Value.ConfigureAwait(false);
        }
        catch
        {
            _graphs.TryRemove(new KeyValuePair<string, Lazy<Task<SubFlowGraph>>>(key, entry));
            throw;
        }
    }
}

using System.Collections.Concurrent;

namespace FlowBlox.UICore.SubFlows;

public sealed class SubFlowGraphCache
{
    public static SubFlowGraphCache Instance { get; } = new();
    private readonly ConcurrentDictionary<string, Lazy<Task<SubFlowGraph>>> _graphs = new();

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

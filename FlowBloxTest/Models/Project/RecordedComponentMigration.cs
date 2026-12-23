using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.FlowBlocks.Json;
using Newtonsoft.Json.Linq;

namespace FlowBloxTest.Models.Project;

internal sealed class RecordedComponentMigration(Version version) : IFlowBloxMigrationStrategy
{
    public Type ComponentType => typeof(JPathSelectorFlowBlock);
    public Version Version { get; } = version;
    internal int Calls { get; private set; }

    public void Migrate(JObject json)
    {
        Calls++;
        json["Path"] = "$.answer";
    }
}

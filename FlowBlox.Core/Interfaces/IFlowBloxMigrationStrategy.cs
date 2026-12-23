using Newtonsoft.Json.Linq;

namespace FlowBlox.Core.Interfaces
{
    public interface IFlowBloxMigrationStrategy
    {
        Type ComponentType { get; }

        Version Version { get; }

        bool RunOnMatchingSourceVersion => false;

        void Migrate(JObject json);
    }
}

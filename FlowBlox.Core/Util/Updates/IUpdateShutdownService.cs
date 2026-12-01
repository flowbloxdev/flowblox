using System.Collections.Generic;
using System.Threading.Tasks;

namespace FlowBlox.Core.Util.Updates;

public interface IUpdateShutdownService
{
    IReadOnlyList<UpdateShutdownTarget> GetTargets();

    Task StopAsync(IReadOnlyList<UpdateShutdownTarget> targets);
}

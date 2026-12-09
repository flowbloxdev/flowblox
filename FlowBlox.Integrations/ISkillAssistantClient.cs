using FlowBlox.Integrations.Models;
namespace FlowBlox.Integrations;

public interface ISkillAssistantClient
{
    Task<SkillResult> SendAssistantAsync(SkillRequest request, CancellationToken cancellationToken);
}
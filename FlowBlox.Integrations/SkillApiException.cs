using System.Net;
namespace FlowBlox.Integrations;

public sealed class SkillApiException(HttpStatusCode statusCode, string errorCode)
    : Exception($"Skill API returned HTTP {(int)statusCode} ({errorCode}).")
{
    public HttpStatusCode StatusCode { get; } = statusCode;
    public string ErrorCode { get; } = errorCode;
}
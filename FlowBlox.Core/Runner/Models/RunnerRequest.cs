using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;

namespace FlowBlox.Core.Runner.Contracts
{
    public sealed class RunnerRequest
    {
        public const string OnnxMasterRegistrationVariable = "FLOWBLOX_ONNX_MASTER_REGISTRATION";

        public string? ParentInputDirectory { get; set; }
        public string? ParentOutputDirectory { get; set; }
        public Guid? SessionGuid { get; set; }
        public string ProjectFile { get; set; }
        public string ProjectSpaceGuid { get; set; }
        public int? ProjectSpaceVersion { get; set; }
        public string ProjectSpaceEndpoint { get; set; }
        public bool ProjectSpaceCacheOnly { get; set; }
        public Dictionary<string, ProjectSpaceDependencyOverride>? ProjectSpaceDependencyOverrides { get; set; }
        public string? OnnxMasterEndpoint { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public string? OnnxMasterRegistration { get; set; }
        public Dictionary<string, string> UserFields { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<string>? PasswordFieldNames { get; set; }
        public Dictionary<string, string> OptionOverrides { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public bool AutoRestart { get; set; } = false;
        public bool AbortOnWarning { get; set; } = false;
        public bool EnableAppNotifications { get; set; } = true;
        public RunnerExternalDebuggingInformation ExternalDebuggingInformation { get; set; }
    }
}

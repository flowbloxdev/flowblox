using FlowBlox.Core.Util.DistributedData;
using FlowBlox.Core.Models.Project;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Util
{
    internal static class SkillProjectCatalog
    {
        public static bool IsSupportedMode(string mode) =>
            string.Equals(mode, "session", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(mode, "distributedData", StringComparison.OrdinalIgnoreCase);

        public static IEnumerable<JObject> GetProjects(string mode, bool includeOutputGroups = false) =>
            string.Equals(mode, "distributedData", StringComparison.OrdinalIgnoreCase)
                ? GetDistributedProjects(includeOutputGroups)
                : GetSessionProjects(includeOutputGroups);

        private static IEnumerable<JObject> GetSessionProjects(bool includeOutputGroups)
        {
            var sessionId = ToolHandlerUtilities.CurrentSessionGuid;
            var projects = SkillProjectSessionStore
                .GetProjects(sessionId)
                .Select(x => ToSessionJson(SkillProjectMetadataReader.Read(x.ProjectFile), isOpen: false, includeOutputGroups))
                .ToList();

            if (SkillProjectSessionStore.TryGetActiveProjectInfo(
                    sessionId,
                    out var activeProject,
                    out var activeProjectFile))
            {
                projects.RemoveAll(x => string.Equals(
                    x.Value<string>("projectFile"),
                    activeProjectFile,
                    StringComparison.OrdinalIgnoreCase));
                projects.Add(ToSessionJson(
                    SkillProjectMetadataReader.Read(activeProject, activeProjectFile),
                    isOpen: true,
                    includeOutputGroups));
            }

            return projects;
        }

        private static IEnumerable<JObject> GetDistributedProjects(bool includeOutputGroups)
        {
            var projects = DistributedDataCatalog.GetDataTypes()
                .Single(x => string.Equals(
                    x.Name,
                    DistributedDataCatalog.SkillProjectType,
                    StringComparison.OrdinalIgnoreCase))
                .FileNames
                .Select(fileName => new
                {
                    FileName = fileName,
                    ProjectFile = DistributedDataCatalog.ResolvePath(
                        DistributedDataCatalog.SkillProjectType,
                        fileName)
                })
                .Where(x => x.ProjectFile != null)
                .Select(x => ToDistributedDataJson(
                    SkillProjectMetadataReader.Read(x.ProjectFile!),
                    x.FileName,
                    includeOutputGroups));

            return projects;
        }

        private static JObject ToSessionJson(SkillProjectMetadata metadata, bool isOpen, bool includeOutputGroups)
        {
            var result = ToJson(metadata, includeOutputGroups);
            result["projectFile"] = metadata.ProjectFile;
            result["isOpen"] = isOpen;
            return result;
        }

        private static JObject ToDistributedDataJson(SkillProjectMetadata metadata, string fileName, bool includeOutputGroups)
        {
            var result = ToJson(metadata, includeOutputGroups);
            result["fileName"] = fileName;
            result["projectFile"] = metadata.ProjectFile;
            return result;
        }

        internal static JObject ToJson(SkillProjectMetadata metadata, bool includeOutputGroups = false)
        {
            var result = new JObject
            {
                ["skillProjectName"] = metadata.ProjectName,
                ["shortDescription"] = metadata.ShortDescription,
                ["description"] = metadata.Description,
                ["inputFields"] = new JArray(metadata.InputFields),
                ["outputFields"] = new JArray(metadata.OutputFields)
            };
            if (includeOutputGroups)
                result["outputs"] = JObject.FromObject(metadata.Outputs);

            if (metadata.InputFieldListOfValues.Count > 0)
                result["inputFieldListOfValues"] = JObject.FromObject(metadata.InputFieldListOfValues);

            result["inputFieldMetadata"] = ToFieldMetadataJson(metadata.InputFieldMetadata, includeDefaults: true);
            if (metadata.MemoryFieldMetadata.Count > 0)
                result["memoryFieldMetadata"] = ToFieldMetadataJson(metadata.MemoryFieldMetadata);

            return result;
        }

        private static JObject ToFieldMetadataJson(
            IReadOnlyDictionary<string, ProjectFieldMetadata> fields,
            bool includeDefaults = false)
        {
            var result = new JObject();
            foreach (var field in fields)
            {
                var metadata = new JObject
                {
                    ["fieldType"] = field.Value.FieldType.ToString(),
                    ["isRequiredAtRuntimeStartup"] = field.Value.IsRequiredAtRuntimeStartup,
                    ["loVType"] = field.Value.LoVType.ToString(),
                    ["clearOnRuntimeStart"] = field.Value.ClearOnRuntimeStart,
                    ["isPassword"] = field.Value.IsPassword,
                    ["syntaxHighlighting"] = field.Value.SyntaxHighlighting
                };
                if (includeDefaults && !field.Value.IsPassword)
                    metadata["defaultValue"] = field.Value.DefaultValue;
                result[field.Key] = metadata;
            }

            return result;
        }
    }
}

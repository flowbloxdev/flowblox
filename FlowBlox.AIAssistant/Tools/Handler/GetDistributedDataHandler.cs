using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.Util.DistributedData;
using FlowBlox.Core.Util.LocalAI;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler
{
    [ToolPurpose("Find bundled files and ONNX model setup presets.")]
    internal sealed class GetDistributedDataHandler : ToolHandlerBase
    {
        public override string Name => "GetDistributedData";

        public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
            Name,
            "Lists bundled filenames and optionally ONNX model setup presets with their script, command and model folder.",
            new JObject
            {
                ["dataType"] = "string? (optional: python, skill_project, demo_prompts, or example_project)",
                ["onnxComponentType"] = "string? (short or fully qualified ONNX component type name for model setup presets)"
            });

        public override Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
        {
            ct.ThrowIfCancellationRequested();
            var requestedType = (args.Value<string>("dataType") ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(requestedType) && !DistributedDataCatalog.IsSupportedType(requestedType))
            {
                return Task.FromResult(ToolHandlerUtilities.Fail(
                    $"Distributed data type '{requestedType}' is not supported."));
            }

            var types = DistributedDataCatalog.GetDataTypes()
                .Where(x => string.IsNullOrWhiteSpace(requestedType) ||
                            string.Equals(x.Name, requestedType, StringComparison.OrdinalIgnoreCase))
                .Select(x => new JObject
                {
                    ["dataType"] = x.Name,
                    ["fileNames"] = new JArray(x.FileNames)
                });

            var result = new JObject
            {
                ["dataTypes"] = new JArray(types)
            };
            var componentType = args.Value<string>("onnxComponentType")?.Trim();
            if (!string.IsNullOrEmpty(componentType))
            {
                var scripts = DistributedDataCatalog.GetPythonScriptNames().ToHashSet(StringComparer.OrdinalIgnoreCase);
                result["onnxPresets"] = new JArray(LocalAIScriptCatalog.Scripts
                    .Where(preset => scripts.Contains(preset.ScriptName)
                        && (string.Equals(preset.FlowBlockType.Name, componentType, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(preset.FlowBlockType.FullName, componentType, StringComparison.OrdinalIgnoreCase)))
                    .Select(preset => new JObject
                    {
                        ["model"] = preset.Model.ToString(),
                        ["distributedScript"] = preset.ScriptName,
                        ["command"] = LocalAISetup.BuildScriptCommand(preset),
                        ["modelFolder"] = preset.ModelFolder,
                        ["chatTemplate"] = preset.ChatTemplate,
                        ["recommendsGpu"] = preset.RecommendsGpu
                    }));
            }
            return Task.FromResult(ToolHandlerUtilities.Ok(result));
        }
    }
}

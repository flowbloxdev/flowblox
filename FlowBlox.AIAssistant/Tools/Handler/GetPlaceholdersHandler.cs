using FlowBlox.Core.Provider.Placeholders;
using FlowBlox.Core.Enums;
using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Placeholders.GenerationStrategy;
using FlowBlox.Core.Provider.Placeholders.InputFile;
using FlowBlox.Core.Util;
using Newtonsoft.Json.Linq;

namespace FlowBlox.AIAssistant.Tools.Handler
{
    [ToolPurpose("Discover placeholders, Vault references and fields.", IncludeContractInBootstrap = true)]
    internal sealed class GetPlaceholdersHandler : ToolHandlerBase
    {
        public override string Name => "GetPlaceholders";

        public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
            Name,
            "Returns available placeholders for string properties and field references for supported scalar properties. " +
            "Includes field placeholders ($FlowBlock::FieldName / $User::FieldName), $Project:: / $Options:: placeholders, " +
            "user-managed $Vault:: references (metadata only, never stored values), $InputFile::Path / $InputFile::RelativePath and $GenerationStrategy:: placeholders.",
            new JObject
            {
                ["types"] = "required: non-empty array of Fields, Project, Options, Vault, InputFiles, GenerationStrategy; e.g. [\"Fields\",\"Vault\"]"
            });

        public override Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
        {
            var names = Enum.GetNames<PlaceholderSource>();
            if (args["types"] is not JArray requested || requested.Count == 0 ||
                requested.Any(item => item.Type != JTokenType.String ||
                    !names.Contains(item.Value<string>(), StringComparer.OrdinalIgnoreCase)))
            {
                return Task.FromResult(ToolHandlerUtilities.Fail(
                    "types must be a non-empty array containing only: " + string.Join(", ", names) + "."));
            }

            var payload = new JObject();
            var summary = new JObject();
            foreach (var source in requested.Values<string>()
                .Select(name => Enum.Parse<PlaceholderSource>(name!, true)).Distinct())
            {
                switch (source)
                {
                    case PlaceholderSource.Fields:
                        var fields = ToolHandlerUtilities.GetRegistry().GetFieldElements()
                            .Where(field => field != null && !string.IsNullOrWhiteSpace(field.FullyQualifiedName))
                            .GroupBy(field => field.FullyQualifiedName, StringComparer.OrdinalIgnoreCase)
                            .Select(group => group.First())
                            .OrderBy(field => field.UserField ? 0 : 1)
                            .ThenBy(field => field.FullyQualifiedName, StringComparer.OrdinalIgnoreCase)
                            .Select(ToFieldPlaceholderInfo).ToArray();
                        payload["fieldPlaceholders"] = new JArray(fields);
                        summary["fieldPlaceholderCount"] = fields.Length;
                        summary["userFieldCount"] = fields.Count(field => field.Value<bool?>("isUserField") == true);
                        summary["runtimeFieldCount"] = fields.Count(field => field.Value<bool?>("isUserField") != true);
                        break;
                    case PlaceholderSource.Project:
                        var properties = ToolHandlerUtilities.GetProject().GetProjectPropertyElements()
                            .Where(property => property != null && !string.IsNullOrWhiteSpace(property.Placeholder))
                            .OrderBy(property => property.Placeholder, StringComparer.OrdinalIgnoreCase)
                            .Select(ToProjectPlaceholderInfo).ToArray();
                        payload["projectPlaceholders"] = new JArray(properties);
                        summary["projectPlaceholderCount"] = properties.Length;
                        break;
                    case PlaceholderSource.Options:
                        var options = FlowBloxOptions.GetOptionInstance().GetOptions()
                            .Where(option => option != null && option.IsPlaceholderEnabled)
                            .Select(ToOptionPlaceholderInfo)
                            .OrderBy(option => option.Value<string>("placeholder"), StringComparer.OrdinalIgnoreCase).ToArray();
                        payload["optionPlaceholders"] = new JArray(options);
                        summary["optionPlaceholderCount"] = options.Length;
                        break;
                    case PlaceholderSource.Vault:
                        payload["vaultPlaceholders"] = new JArray(FlowBlox.Core.Util.Vault.FlowBloxVault.GetReferences().Select(entry => new JObject
                        {
                            ["name"] = entry.Name,
                            ["description"] = entry.Description,
                            ["placeholder"] = entry.Reference,
                            ["isPassword"] = entry.IsPassword
                        }));
                        break;
                    case PlaceholderSource.InputFiles:
                        var inputFiles = FlowBloxInputFilePlaceholderProvider.GetElements(ToolHandlerUtilities.GetProject().ProjectInputDirectory)
                            .Where(file => file != null && !string.IsNullOrWhiteSpace(file.Placeholder))
                            .OrderBy(file => file.Placeholder, StringComparer.OrdinalIgnoreCase)
                            .Select(ToInputFilePlaceholderInfo).ToArray();
                        payload["inputFilePlaceholders"] = new JArray(inputFiles);
                        summary["inputFilePlaceholderCount"] = inputFiles.Length;
                        break;
                    case PlaceholderSource.GenerationStrategy:
                        var generation = FlowBloxGenerationStrategyPlaceholderProvider.GetElements()
                            .Where(element => element != null && !string.IsNullOrWhiteSpace(element.Placeholder))
                            .OrderBy(element => element.Placeholder, StringComparer.OrdinalIgnoreCase)
                            .Select(ToGenerationStrategyPlaceholderInfo).ToArray();
                        payload["generationStrategyPlaceholders"] = new JArray(generation);
                        summary["generationStrategyPlaceholderCount"] = generation.Length;
                        break;
                }
            }
            if (summary.HasValues)
                payload["summary"] = summary;
            payload["hint"] = "Use placeholders in text properties and input parameters; field references also support scalar properties.";
            if (payload.ContainsKey("vaultPlaceholders"))
                payload["hint"] = payload["hint"]!.Value<string>() + " Vault references are allowed only in project Input field values and Skill inputParameters; never in Memory fields or directly in FlowBlock properties.";
            return Task.FromResult(ToolHandlerUtilities.Ok(payload));
        }

        private static JObject ToFieldPlaceholderInfo(FieldElement field)
        {
            var isUserField = field.UserField;

            return new JObject
            {
                ["placeholder"] = field.FullyQualifiedName,
                ["fullyQualifiedFieldName"] = field.FullyQualifiedName,
                ["fieldName"] = field.Name ?? string.Empty,
                ["isUserField"] = isUserField,
                ["userFieldType"] = isUserField ? field.UserFieldType.ToString() : string.Empty,
                ["originFlowBlockName"] = isUserField ? string.Empty : field.FlowBlockName ?? string.Empty,
                ["origin"] = isUserField ? "UserField" : "FlowBlockResultField",
                ["fieldType"] = field.FieldType?.FieldType.ToString() ?? string.Empty
            };
        }

        private static JObject ToProjectPlaceholderInfo(FlowBloxProjectPropertyElement propertyElement)
        {
            return new JObject
            {
                ["placeholder"] = propertyElement.Placeholder,
                ["key"] = propertyElement.Key ?? string.Empty,
                ["displayName"] = propertyElement.DisplayName ?? string.Empty,
                ["description"] = propertyElement.Description ?? string.Empty,
                ["origin"] = "ProjectProperty"
            };
        }

        private static JObject ToOptionPlaceholderInfo(OptionElement optionElement)
        {
            return new JObject
            {
                ["placeholder"] = FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Options, optionElement.Name),
                ["name"] = optionElement.Name ?? string.Empty,
                ["displayName"] = optionElement.DisplayName ?? optionElement.Name ?? string.Empty,
                ["description"] = optionElement.Description ?? string.Empty,
                ["optionType"] = optionElement.Type.ToString(),
                ["origin"] = "Option"
            };
        }

        private static JObject ToInputFilePlaceholderInfo(FlowBloxInputFilePlaceholderElement inputFileElement)
        {
            return new JObject
            {
                ["placeholder"] = inputFileElement.Placeholder,
                ["key"] = inputFileElement.Key ?? string.Empty,
                ["displayName"] = inputFileElement.DisplayName ?? string.Empty,
                ["description"] = inputFileElement.Description ?? string.Empty,
                ["origin"] = "InputFile"
            };
        }

        private static JObject ToGenerationStrategyPlaceholderInfo(FlowBloxGenerationStrategyPlaceholderElement generationStrategyElement)
        {
            return new JObject
            {
                ["placeholder"] = generationStrategyElement.Placeholder,
                ["key"] = generationStrategyElement.Key ?? string.Empty,
                ["displayName"] = generationStrategyElement.DisplayName ?? string.Empty,
                ["description"] = generationStrategyElement.Description ?? string.Empty,
                ["origin"] = "GenerationStrategyData"
            };
        }
    }
}

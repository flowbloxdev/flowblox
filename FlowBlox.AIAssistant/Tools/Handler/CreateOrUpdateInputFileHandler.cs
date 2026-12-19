using FlowBlox.Core.Provider.Placeholders;
using FlowBlox.Core.Enums;
using FlowBlox.AIAssistant.Models;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Util.DistributedData;
using Newtonsoft.Json.Linq;
using System.Text;

namespace FlowBlox.AIAssistant.Tools.Handler
{
    [ToolPurpose("Create or update a managed input file.")]
    internal sealed class CreateOrUpdateInputFileHandler : ToolHandlerBase
    {
        private static readonly string[] SupportedConverters =
        [
            Csv2XlsxConverter.Name,
            Csv2XlsConverter.Name
        ];

        public override AssistantScope Scope => AssistantScope.Project;

        public override string Name => "CreateOrUpdateInputFile";
        public override bool ChangesActiveProject => true;

        public override ToolDefinition Definition => ToolHandlerUtilities.CreateDefinition(
            Name,
            "Creates or updates a managed input file from text, distributed data, a bundled Python script reference or an ExecuteProject input file.",
            new JObject
            {
                ["key"] = "string (relative input path; defaults to distributedScript when omitted)",
                ["generatedTemplate"] = "object? ({ textContent: string, converter?: string })",
                ["copyFromDistributedData"] = "object? ({ dataType: string, fileName: string })",
                ["distributedScript"] = "string? (bundled Python filename; stores a reference)",
                ["inheritFrom"] = "object? ({ executeProject: string (block name), inputFile: string (relative path) }); exactly one content source",
                ["supportedConverters"] = new JArray(SupportedConverters),
                ["syncMode"] = "string? (CreateIfNotExists|AlwaysOverwrite; defaults to AlwaysOverwrite for distributedScript, otherwise CreateIfNotExists)",
                ["command"] = "string? (optional command; can use $InputFile::Path)",
                ["executeBeforeRuntime"] = "bool? (optional; execute command before runtime start)",
                ["usageHint"] =
                    "Use exactly one content source. For bundled Python scripts prefer distributedScript. " +
                    "Set generatedTemplate.converter='Csv2XlsxConverter' or 'Csv2XlsConverter' to convert CSV text to Excel. " +
                    "Set command for on-demand execution through ExecuteInputFileCommand; add executeBeforeRuntime only for automatic execution scenarios. No attachments."
            });

        public override Task<ToolResponse> HandleAsync(JObject args, CancellationToken ct)
        {
            try
            {
                var project = ToolHandlerUtilities.GetProject();
                project.InputFiles ??= new List<FlowBloxInputFile>();

                var distributedScript = args.Value<string>("distributedScript")?.Trim();
                var key = (args.Value<string>("key") ?? distributedScript ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(key))
                    return Task.FromResult(ToolHandlerUtilities.Fail("key is required."));

                FlowBloxInputFileHelper.ValidateRelativePathOrThrow(key);
                var normalizedKey = FlowBloxInputFileHelper.NormalizeRelativePath(key);

                var generatedTemplate = args["generatedTemplate"] as JObject;
                var distributedData = args["copyFromDistributedData"] as JObject;
                var inheritFrom = args["inheritFrom"] as JObject;
                if (new object[] { generatedTemplate, distributedData, inheritFrom, distributedScript }
                    .Count(source => source != null) != 1)
                {
                    return Task.FromResult(ToolHandlerUtilities.Fail(
                        "Provide exactly one content source: generatedTemplate, copyFromDistributedData, distributedScript or inheritFrom."));
                }

                var converter = (generatedTemplate?.Value<string>("converter") ?? string.Empty).Trim();
                string textContent = string.Empty;
                string contentSource;
                if (generatedTemplate != null)
                {
                    textContent = generatedTemplate.Value<string>("textContent") ?? string.Empty;
                    contentSource = "generatedTemplate";
                }
                else if (inheritFrom != null)
                {
                    contentSource = "inheritFrom";
                }
                else if (distributedScript != null)
                {
                    if (DistributedDataCatalog.ResolvePath(DistributedDataCatalog.PythonType, distributedScript) == null)
                        return Task.FromResult(ToolHandlerUtilities.Fail($"Unknown bundled Python script '{distributedScript}'."));
                    contentSource = "distributedScript";
                }
                else
                {
                    var distributedDataCopy = DistributedDataCopyResolver.Resolve(distributedData!);
                    textContent = distributedDataCopy.Content;
                    contentSource = distributedDataCopy.Source;
                }

                var contentBytes = ConvertContent(textContent, converter);

                var syncMode = ParseSyncMode(args.Value<string>("syncMode"), distributedScript != null
                    ? FlowBloxInputFileSyncMode.AlwaysOverwrite
                    : FlowBloxInputFileSyncMode.CreateIfNotExists);
                var existing = project.InputFiles.FirstOrDefault(x =>
                    string.Equals(
                        FlowBloxInputFileHelper.NormalizeRelativePath(x?.RelativePath ?? string.Empty),
                        normalizedKey,
                        StringComparison.OrdinalIgnoreCase));

                var created = existing == null;
                var inputFile = existing ?? new FlowBloxInputFile();
                if (inputFile.IsDistributedScript && distributedScript == null)
                    return Task.FromResult(ToolHandlerUtilities.Fail("Remove the bundled script reference before replacing it with uploaded or generated content."));
                inputFile.RelativePath = normalizedKey;
                if (inheritFrom != null)
                {
                    var blockName = inheritFrom.Value<string>("executeProject");
                    var block = FlowBloxInputFileInheritance.GetExecuteProjects(project)
                        .SingleOrDefault(candidate => string.Equals(candidate.Name, blockName, StringComparison.OrdinalIgnoreCase))
                        ?? throw new InvalidOperationException("inheritFrom.executeProject must name an ExecuteProject block in this project.");
                    FlowBloxInputFileInheritance.Inherit(project, inputFile, block, inheritFrom.Value<string>("inputFile"));
                }
                else if (distributedScript != null)
                {
                    inputFile.DistributedScriptFileName = distributedScript;
                }
                else
                {
                    inputFile.ContentBytes = contentBytes;
                }
                inputFile.SyncMode = syncMode;
                inputFile.Command = args.Value<string>("command") ?? inputFile.Command;
                inputFile.ExecuteBeforeRuntime = args.Value<bool?>("executeBeforeRuntime") ?? inputFile.ExecuteBeforeRuntime;

                if (created)
                    project.InputFiles.Add(inputFile);

                FlowBloxInputFileHelper.PrepareInputDirectory(project);

                var materializedPath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(
                    project.ProjectInputDirectory,
                    normalizedKey);

                var payload = new JObject
                {
                    ["created"] = created,
                    ["updated"] = !created,
                    ["key"] = normalizedKey,
                    ["syncMode"] = syncMode.ToString(),
                    ["contentSource"] = contentSource,
                    ["converterUsed"] = string.IsNullOrWhiteSpace(converter) ? "None" : converter,
                    ["supportedConverters"] = new JArray(SupportedConverters),
                    ["sizeBytes"] = inputFile.SizeBytes,
                    ["distributedScript"] = inputFile.DistributedScriptFileName,
                    ["command"] = inputFile.Command ?? string.Empty,
                    ["executeBeforeRuntime"] = inputFile.ExecuteBeforeRuntime,
                    ["placeholderHint"] = FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.InputFile, "Path"),
                    ["materializedPath"] = materializedPath,
                    ["projectInputDirectory"] = project.ProjectInputDirectory ?? string.Empty
                };

                return Task.FromResult(ToolHandlerUtilities.Ok(payload));
            }
            catch (Exception ex)
            {
                return Task.FromResult(ToolHandlerUtilities.Fail(ex.Message));
            }
        }

        private static byte[] ConvertContent(string textContent, string converter)
        {
            if (string.IsNullOrWhiteSpace(converter))
                return Encoding.UTF8.GetBytes(textContent ?? string.Empty);

            if (string.Equals(converter, Csv2XlsxConverter.Name, StringComparison.OrdinalIgnoreCase))
                return Csv2XlsxConverter.Convert(textContent ?? string.Empty);

            if (string.Equals(converter, Csv2XlsConverter.Name, StringComparison.OrdinalIgnoreCase))
                return Csv2XlsConverter.Convert(textContent ?? string.Empty);

            throw new InvalidOperationException(
                $"Unsupported converter '{converter}'. Supported converters: {string.Join(", ", SupportedConverters)}.");
        }

        private static FlowBloxInputFileSyncMode ParseSyncMode(string value, FlowBloxInputFileSyncMode defaultMode)
        {
            if (string.IsNullOrWhiteSpace(value))
                return defaultMode;

            if (Enum.TryParse<FlowBloxInputFileSyncMode>(value.Trim(), true, out var parsed))
                return parsed;

            return FlowBloxInputFileSyncMode.CreateIfNotExists;
        }
    }
}




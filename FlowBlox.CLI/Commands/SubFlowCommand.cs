using System.Xml.Linq;
using FlowBlox.CLI.Options;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Projects.SubFlows;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;

namespace FlowBlox.CLI.Commands;

internal static class SubFlowCommand
{
    private const string OverridesProperty = nameof(FlowBloxProjectLocalData.ProjectSpaceDependencyOverrides);

    public static int Run(SubFlowOptions options)
    {
        try
        {
            ExecuteAsync(options).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception exception)
        {
            Console.Error.WriteLine(exception.Message);
            return exception is ArgumentException ? 2 : 1;
        }
    }

    private static async Task ExecuteAsync(SubFlowOptions options)
    {
        Validate(options);
        var file = Path.GetFullPath(options.ProjectFile);
        var definition = await File.ReadAllTextAsync(file).ConfigureAwait(false);
        var sidecar = Path.ChangeExtension(file, ".fblocaldata");
        var originalMetadata = File.Exists(sidecar) ? await File.ReadAllTextAsync(sidecar).ConfigureAwait(false) : null;
        var metadata = originalMetadata == null ? new JObject() : JObject.Parse(originalMetadata);
        var overrides = metadata[OverridesProperty]?.ToObject<Dictionary<string, ProjectSpaceDependencyOverride>>() ?? new();
        if (options.Private || (options.Action == "update" && options.Source != "configured"))
            await new FlowBloxAutoLoginExecutor().TryAutoLoginAsync().ConfigureAwait(false);

        if (options.Action == "update" && options.Source == "configured")
        {
            var keys = options.All ? overrides.Keys.ToArray() : options.Keys.Distinct().ToArray();
            var removed = keys.Count(overrides.Remove);
            SaveOverrides(file, definition, sidecar, originalMetadata, metadata, overrides, removed, 0);
            return;
        }

        var graph = await new SubFlowProjectResolver().LoadSavedGraphAsync(file, definition, originalMetadata, overrides)
            .ConfigureAwait(false);
        if (options.Action == "get")
        {
            Console.WriteLine(SubFlowXml.Create(graph));
            return;
        }

        await UpdateAsync(options, file, definition, sidecar, originalMetadata, metadata, overrides, graph).ConfigureAwait(false);
    }

    private static async Task UpdateAsync(
        SubFlowOptions options,
        string file,
        string definition,
        string sidecar,
        string? originalMetadata,
        JObject metadata,
        Dictionary<string, ProjectSpaceDependencyOverride> overrides,
        SubFlowGraph graph)
    {
        if (options.All && (graph.IsTruncated || graph.Nodes.Any(node => node.Project.IsUnavailable || node.Project.MetadataUnavailable)))
            throw new InvalidOperationException("The graph is incomplete. Use the XML output to update explicit call keys.");

        var calls = SubFlowVersionSelection.GetCalls(graph)
            .Where(call => call.Reference.OverrideKey != null)
            .DistinctBy(call => call.Reference.OverrideKey)
            .ToDictionary(call => call.Reference.OverrideKey!);
        var keys = options.All ? calls.Keys.ToArray() : options.Keys.Distinct().ToArray();
        var selection = new SubFlowVersionSelection(calls.Values.Select(call => call.Reference));
        var updated = 0;
        var skipped = 0;
        foreach (var key in keys)
        {
            if (!calls.TryGetValue(key, out var call))
                throw new ArgumentException($"Call key '{key}' was not found. Use subflows get to read the current call keys.");

            var owned = await selection.IsOwnedAsync(call.Reference).ConfigureAwait(false);
            var localFile = owned ? selection.FindLocalWorkingFile(call.Reference) : null;
            var canSet = owned
                && (options.Source != "manual" || call.Child.SpaceProject?.Versions?.Any(
                    version => version.VersionNumber == options.Version && version.HasContent != false) == true);
            if (!canSet)
            {
                if (!options.All)
                    throw new InvalidOperationException($"The project is not owned or the requested source is unavailable for call '{key}'.");
                skipped++;
                continue;
            }

            overrides[key] = CreateOverride(options, localFile);
            updated++;
        }

        SaveOverrides(file, definition, sidecar, originalMetadata, metadata, overrides, updated, skipped);
    }

    private static ProjectSpaceDependencyOverride CreateOverride(SubFlowOptions options, string? localFile) =>
        options.Source switch
        {
            "remote-working" => SubFlowVersionSelection.WorkingOverride(ProjectSpaceWorkingCopyMode.Remote, null),
            "prefer-local-working" => SubFlowVersionSelection.WorkingOverride(ProjectSpaceWorkingCopyMode.PreferLocal, localFile),
            "manual" => new ProjectSpaceDependencyOverride { Source = ProjectSpaceVersionSource.Manual, Version = options.Version },
            _ => new ProjectSpaceDependencyOverride { Source = ProjectSpaceVersionSource.LatestStableOrWorking }
        };

    private static void SaveOverrides(
        string file,
        string definition,
        string sidecar,
        string? originalMetadata,
        JObject metadata,
        Dictionary<string, ProjectSpaceDependencyOverride> overrides,
        int updated,
        int skipped)
    {
        if (updated > 0)
        {
            if (overrides.Count == 0)
                metadata.Remove(OverridesProperty);
            else
                metadata[OverridesProperty] = JObject.FromObject(overrides, JsonSerializer.Create(
                    new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore, Converters = [new StringEnumConverter()] }));

            // Write alongside the sidecar so replacing it stays on the same volume.
            var temporary = $"{sidecar}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.WriteAllText(temporary, metadata.ToString(Formatting.Indented));
                var currentMetadata = File.Exists(sidecar) ? File.ReadAllText(sidecar) : null;
                if (currentMetadata != originalMetadata || File.ReadAllText(file) != definition)
                    throw new IOException("The project or its local settings changed while the command was running. Retry with the current files.");

                File.Move(temporary, sidecar, overwrite: originalMetadata != null);
            }
            finally
            {
                File.Delete(temporary);
            }
        }

        Console.WriteLine(new XElement("subflowUpdate", new XAttribute("updated", updated), new XAttribute("skipped", skipped)));
    }

    private static void Validate(SubFlowOptions options)
    {
        var hasKeys = options.Keys.Any();
        if (options.Action is not ("get" or "update"))
            throw new ArgumentException("Specify subflows get or subflows update.");
        if (options.Action == "get")
        {
            if (options.All || hasKeys || options.Source != null || options.Version.HasValue)
                throw new ArgumentException("Only update accepts call keys and source options.");
            return;
        }

        if (options.All == hasKeys)
            throw new ArgumentException("Specify either --key or --all.");
        if (options.Source is not ("configured" or "remote-working" or "prefer-local-working" or "latest-stable-or-working" or "manual"))
            throw new ArgumentException("Specify a valid --source. See subflows --help.");
        if (options.Source == "manual" ? options.Version is not > 0 : options.Version.HasValue)
            throw new ArgumentException("Use --version with a positive stable version number only for the manual source.");
    }
}

using FlowBlox.Core.Constants;
using FlowBlox.Integrations.Models;

namespace FlowBlox.Core.Models.Project.Launcher;

/// <summary>
/// Project-scoped speech metadata is stored separately from profile values.
/// </summary>
public sealed class ProjectSpeechConfigurations
{
    public static ProjectSpeechConfigurations Instance { get; } = new(
        Path.Combine(GlobalPaths.UserDataDirectory, "speech", "projects.json"));

    private readonly LauncherJsonStore<SpeechProjectConfiguration> _store;

    public ProjectSpeechConfigurations(string path)
    {
        _store = new LauncherJsonStore<SpeechProjectConfiguration>(path);
    }

    public IReadOnlyList<SpeechProjectConfiguration> GetAll() => _store.Read();

    public SpeechProjectConfiguration Get(Guid projectGuid) =>
        _store.Read().SingleOrDefault(item => item.ProjectGuid == projectGuid)
        ?? new SpeechProjectConfiguration { ProjectGuid = projectGuid };

    public void Save(SpeechProjectConfiguration configuration, string? expectedState = null)
    {
        if (configuration.ProjectGuid == Guid.Empty)
            throw new ArgumentException("Project identity is required.");
        if (configuration.Commands.Any(command => command.Enabled
            && (string.IsNullOrWhiteSpace(command.Name) || command.ProfileId == Guid.Empty)))
            throw new ArgumentException("Enabled commands require a name and a saved profile.");
        if (configuration.Parameters.Select(parameter => parameter.FieldName)
            .Distinct(StringComparer.OrdinalIgnoreCase).Count() != configuration.Parameters.Count)
            throw new ArgumentException("Duplicate field metadata.");
        var names = configuration.Commands.Where(command => command.Enabled)
            .SelectMany(command => command.Aliases.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Prepend(command.Name.Trim()))
            .ToList();
        if (names.Distinct(StringComparer.OrdinalIgnoreCase).Count() != names.Count)
            throw new ArgumentException("Command names and aliases must be unique.");
        _store.Update(items =>
        {
            var current = items.SingleOrDefault(item => item.ProjectGuid == configuration.ProjectGuid)
                ?? new SpeechProjectConfiguration { ProjectGuid = configuration.ProjectGuid };
            if (expectedState != null && Newtonsoft.Json.JsonConvert.SerializeObject(current) != expectedState)
                throw new InvalidOperationException("Speech configuration changed concurrently. Reload before saving.");
            items.RemoveAll(item => item.ProjectGuid == configuration.ProjectGuid);
            items.Add(configuration);
        });
    }
}
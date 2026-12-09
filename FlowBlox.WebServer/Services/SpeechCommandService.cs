using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Integrations;
using FlowBlox.Integrations.Models;
using FlowBlox.WebServer.Models;

namespace FlowBlox.WebServer.Services;

/// <summary>
/// Resolves project-scoped speech commands against current fields and the existing dashboard runner.
/// </summary>
public sealed class SpeechCommandService(DashboardService dashboard)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, SpeechDialog> _dialogs = new();

    public async Task<SkillResult> ProcessAsync(SkillJob job, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            using var culture = new SpeechCultureScope(job.Payload.Locale);
            if (job.ExpiresUtc <= DateTimeOffset.UtcNow)
                return Error("ExpiredRequest");
            foreach (var old in _dialogs.Where(pair => pair.Value.ExpiresUtc <= DateTimeOffset.UtcNow).Select(pair => pair.Key).ToList())
                _dialogs.Remove(old);
            var configurations = ProjectSpeechConfigurations.Instance.GetAll();
            if (job.Payload.CommandName == "__list")
                return new SkillResult
                {
                    Kind = "commands",
                    Commands = configurations.SelectMany(item => item.Commands).Where(item => item.Enabled).Select(item => item.Name).ToList()
                };
            SpeechDialog dialog;
            SpeechProjectConfiguration configuration;
            SpeechCommand command;
            if (!string.IsNullOrEmpty(job.Payload.DialogId))
            {
                if (!_dialogs.TryGetValue(job.Payload.DialogId, out var current) || current.Owner != job.Owner || current.Locale != SpeechLanguage.Normalize(job.Payload.Locale))
                    return Error("ExpiredDialog");
                dialog = current;
                configuration = configurations.SingleOrDefault(item => item.ProjectGuid == dialog.ProjectGuid)
                    ?? throw new InvalidOperationException("Speech project was removed.");
                command = configuration.Commands.SingleOrDefault(item => item.Id == dialog.CommandId && item.Enabled)
                    ?? throw new InvalidOperationException("Speech command was removed.");
            }
            else
            {
                var matches = configurations.SelectMany(project => project.Commands
                    .Where(item => item.Enabled && SpeechConfigurationSync.Matches(item, job.Payload.CommandName))
                    .Select(item => (Project: project, Command: item))).ToList();
                if (matches.Count != 1)
                    return Error(matches.Count == 0 ? "UnknownCommand" : "AmbiguousCommand");
                configuration = matches[0].Project;
                command = matches[0].Command;
                dialog = new SpeechDialog { Owner = job.Owner, Locale = SpeechLanguage.Normalize(job.Payload.Locale), ProjectGuid = configuration.ProjectGuid, CommandId = command.Id };
            }
            var (project, form) = await FindProjectAsync(configuration.ProjectGuid, configuration.CatalogProjectId);
            var profile = dashboard.InputConfigurations.GetForProject(project.Shortcut)
                .SingleOrDefault(item => item.Id == command.ProfileId && !item.IsReadOnly)
                ?? throw new InvalidOperationException("Saved profile was removed.");
            var fields = form.Fields.Select(field => new CommandField
            {
                Name = field.Name,
                Value = profile.GetInputValue(field),
                Required = field.IsRequiredAtRuntimeStartup,
                Secret = field.IsPassword,
                AllowedValues = field.GetValueDropDownMode() == DropDownMode.SelectionOnly
                    ? field.GetPossibleValues().Select(item => item.Value).ToList() : []
            }).ToList();
            var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                JsonSerializer.Serialize(new { configuration, profile.Id, profile.Request, fields }))));
            if (dialog.Fingerprint.Length > 0 && dialog.Fingerprint != fingerprint)
            {
                _dialogs.Remove(dialog.Id);
                return Error("ChangedProfile");
            }
            dialog.Fingerprint = fingerprint;
            if (dialog.AwaitingConfirmation)
            {
                if (!job.Payload.Confirmed || job.Payload.Answer != null || job.Payload.Inputs.Count > 0)
                    return Error("NotConfirmed");
            }
            else if (!string.IsNullOrEmpty(dialog.PendingField) && job.Payload.Answer != null)
                dialog.Inputs[dialog.PendingField] = job.Payload.Answer;
            else if (job.Payload.Answer != null)
                return Error("NoQuestion");
            foreach (var input in job.Payload.Inputs)
                dialog.Inputs[input.Key] = input.Value;
            var result = CommandPreparation.Prepare(fields, configuration.Parameters, dialog.Inputs);
            if (result.Kind == "error")
                return result;
            if (result.Kind == "question")
            {
                dialog.PendingField = result.FieldName;
                dialog.AwaitingConfirmation = false;
                result.DialogId = dialog.Id;
                _dialogs[dialog.Id] = dialog;
                return result;
            }
            if (command.RequireConfirmation && !dialog.AwaitingConfirmation)
            {
                dialog.PendingField = null;
                dialog.AwaitingConfirmation = true;
                _dialogs[dialog.Id] = dialog;
                return new SkillResult
                {
                    Kind = "confirmation",
                    DialogId = dialog.Id,
                    MessageCode = "ConfirmCommand",
                    MessageArguments = [command.Name]
                };
            }

            if (job.ExpiresUtc <= DateTimeOffset.UtcNow)
                return Error("ExpiredRequest");
            cancellationToken.ThrowIfCancellationRequested();
            form.Values = fields.ToDictionary(field => field.Name, field => field.Value, StringComparer.OrdinalIgnoreCase);
            var allowedOptions = dashboard.AvailableOptions.Select(option => option.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            form.Overrides = profile.Request.OptionOverrides.Where(pair => allowedOptions.Contains(pair.Key))
                .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
            // Remove before starting: an uncertain runner start must never be retried through this dialog.
            _dialogs.Remove(dialog.Id);
            // Reserve the launch observation and network reply before the request's hard deadline.
            var latestStart = job.ExpiresUtc - SpeechLaunchPhase.Duration - SpeechLaunchPhase.ReplyReserve;
            if (latestStart <= DateTimeOffset.UtcNow)
                return Error("ExpiredRequest");
            var execution = await dashboard.StartAsync(project.Id, form, latestStart);
            return await SpeechLaunchPhase.ObserveAsync(execution, dashboard.Executions, cancellationToken);
        }
        finally { _gate.Release(); }
    }

    public async Task<(WebProject Project, ProjectForm Form)> FindProjectAsync(Guid projectGuid, string? catalogProjectId = null)
    {
        if (dashboard.Projects.Count == 0)
            await dashboard.RefreshProjectsAsync();
        var preferredId = catalogProjectId ?? ProjectSpeechConfigurations.Instance.Get(projectGuid).CatalogProjectId;
        var preferred = dashboard.Projects.SingleOrDefault(project => project.Id == preferredId);
        if (preferred != null)
        {
            var preferredForm = await dashboard.LoadFormAsync(preferred.Id);
            if (preferredForm.ProjectGuid != projectGuid)
                throw new InvalidOperationException("The selected catalog entry no longer identifies the configured project.");
            return (preferred, preferredForm);
        }
        var matches = new List<(WebProject Project, ProjectForm Form)>();
        foreach (var project in dashboard.Projects)
        {
            try
            {
                var form = await dashboard.LoadFormAsync(project.Id);
                if (form.ProjectGuid == projectGuid)
                    matches.Add((project, form));
            }
            catch (Exception exception) when (exception is IOException or KeyNotFoundException)
            {
                // A stale unrelated catalog entry does not prevent configuring a different project.
            }
        }
        if (matches.Count != 1)
            throw new InvalidOperationException("Speech project is missing or ambiguous in the dashboard catalog.");
        return matches[0];
    }

    private static SkillResult Error(string code) => new() { Kind = "error", MessageCode = code };
}
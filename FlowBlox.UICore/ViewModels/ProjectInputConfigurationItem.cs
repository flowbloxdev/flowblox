using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.Core.Util.Resources;

using Texts = FlowBlox.UICore.Shared.Resources.ProjectLauncherTexts;

namespace FlowBlox.UICore.ViewModels;

public class ProjectInputConfigurationItemBase
{
    public ProjectInputConfiguration Configuration { get; }
    public string Name => Configuration.Name;
    public bool CanRename => !Configuration.IsReadOnly;
    public string Description => Configuration.IsReadOnly ? Text("LocalConfigurationReadOnly") : Name;
    public ProjectInputConfigurationStatus Status { get; }
    public bool HasMissingRequiredFields => Status.MissingRequiredFields.Count > 0;
    public string FilledSummary => string.Format(Text("ConfigurationFilled"), Status.FilledCount, Status.TotalCount);
    public string RequiredSummary => HasMissingRequiredFields
        ? string.Format(Text("ConfigurationMissing"), Status.MissingRequiredFields.Count)
        : Text("ConfigurationComplete");
    public string MissingFields => string.Join(", ", Status.MissingRequiredFields);

    public ProjectInputConfigurationItemBase(ProjectInputConfiguration configuration, IEnumerable<FieldElement> fields)
    {
        Configuration = configuration;
        Status = configuration.GetStatus(fields);
    }

    private static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(Texts));
}

using Avalonia.Controls;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.Testing;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Resolver;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class TestDefinitionViewModel(Window owner, bool readOnly = false) : TestDefinitionViewModelBase(PropertyControlResolver.Dispatch, readOnly)
{
    protected override Task ShowExecutionErrorAsync(string message) => ShowErrorAsync(message);

    private static async Task ShowErrorAsync(string message) =>
        await FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
            message, FlowBloxResourceUtil.GetLocalizedString("Title", typeof(TestDefinitionTexts)), FlowBloxMessageBoxTypes.Error);

    protected override async Task<bool> EditConfigurationAsync(FlowBloxFieldTestConfiguration configuration)
    {
        var dialog = new Views.PropertyWindow(new UICore.Views.PropertyWindowArgs(configuration))
        {
            Icon = owner.Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return await dialog.ShowDialog<bool>(owner);
    }

    protected override async Task<string> EditInputAsync(string content)
    {
        var dialog = new EditContentView(content, enableFieldSelection: true)
        {
            Icon = owner.Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return await dialog.ShowDialog<bool>(owner) ? dialog.ContentText : null!;
    }

    protected override async Task<FlowBlockOutDatasetFieldValueMapping> SelectOutputFieldAsync(FlowBlockOutDataset dataset)
    {
        var dialog = new MultiValueSelectionDialog(
            FlowBloxResourceUtil.GetLocalizedString("Title", typeof(FieldSelectionTexts)),
            string.Empty,
            new GenericSelectionHandler<FlowBlockOutDatasetFieldValueMapping>(dataset.FieldValueMappings, item => item.Field.Name))
        {
            Icon = owner.Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return await dialog.ShowDialog<bool>(owner) ? (dialog.SelectedItem?.Value as FlowBlockOutDatasetFieldValueMapping)! : null!;
    }

    protected override void OpenText(string text, string subject) =>
        FlowBloxServiceLocator.Instance.GetService<IAssistantDesktopServices>().OpenInEditor(text, subject);
}

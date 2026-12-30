#nullable enable

using System.Threading.Tasks;
using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.Core.Models.Project;
using Avalonia.Controls;
using FlowBlox.UICore.Utilities;
using FlowBlox.Core.Models.Components;
using System.Collections.Generic;
using FlowBlox.Core.Models.FlowBlocks.Base;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class NativeEditorDialogs(IOwnerService owners) :
    FlowBlox.UICore.Avalonia.IComponentWindowService,
    IExecutionIndexDialogService,
    IProjectGridSettingsDialogService,
    IGenericSelectionDialogService,
    IDemoPromptsDialogService,
    IUnusedRequiredFieldsDialogService,
    INotificationSettingsDialogService,
    IProblemTraceDialogService,
    IManagedObjectDialogs,
    ITestDefinitionDialogs,
    IProjectPanelDialogs
{
    public async Task<int?> ShowAsync(int executionIndex)
    {
        var dialog = new ExecutionIndexWindow(executionIndex);
        return await ShowDialogAsync(dialog) ? dialog.Result : null;
    }

    public Task<bool> ShowAsync(FlowBloxProject project) => ShowDialogAsync(new ProjectPanelGridSettingsWindow(project));

    public async Task<DisplayItem?> ShowAsync(string title, string description, GenericSelectionHandler selection)
    {
        var dialog = new MultiValueSelectionDialog(title, description, selection);
        return await ShowDialogAsync(dialog) ? dialog.SelectedItem : null;
    }

    public async Task<string?> ShowDemoPromptsAsync()
    {
        var dialog = new DemoPromptsWindow();
        return await ShowDialogAsync(dialog) ? dialog.SelectedPrompt : null;
    }

    public async Task<IReadOnlyList<FieldElement>?> ShowAsync(IEnumerable<FieldElement> fields)
    {
        var dialog = new UnusedRequiredFieldsWindow(fields);
        return await ShowDialogAsync(dialog) ? dialog.ViewModel.GetSelectedFields() : null;
    }

    public async Task ShowNotificationSettingsAsync(BaseFlowBlock flowBlock) =>
        await ShowDialogAsync(new ManageNotificationsWindow(flowBlock));

    private Task<bool> ShowDialogAsync(Window dialog) => NativeDialogHost.ShowAsync(dialog, owners);

    public Task<bool> ShowAsync(Window window) => ShowDialogAsync(window);

    public async Task ShowProblemTraceAsync(FlowBlox.Core.Models.Runtime.ProblemTrace trace) =>
        await ShowDialogAsync(new ProblemTraceWindow(trace, field =>
            FlowBlox.UICore.Shared.Utilities.DesktopFileEditor.OpenUsingEditor(field.Value, field.FullyQualifiedName)));

    public Task<bool> EditAsync(FlowBlox.Core.Interfaces.IManagedObject managedObject, bool readOnly, bool isNew)
    {
        return FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<IPropertyObjectDialogs>()
            .EditAsync(managedObject, null!, readOnly, isNew);
    }

    public Task<bool> ConfirmDeleteAsync(FlowBlox.Core.Models.Deletion.DeletionReport report)
    {
        if (!report.HasDependencies)
            return Task.FromResult(true);

        return ShowDialogAsync(new DeletionConfirmationWindow(report));
    }

    public Task<bool> EditTestAsync(FlowBlox.Core.Models.Testing.FlowBloxTestDefinition definition, BaseFlowBlock? currentFlowBlock)
    {
        var dialog = new TestDefinitionView(definition, currentFlowBlock);
        return ShowDialogAsync(dialog);
    }

    public async Task EditComponentAsync(object target, bool readOnly, string property, FlowBlox.Core.Models.Base.FlowBloxReactiveObject instance, object parent)
    {
        var dialog = new PropertyWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(
            target, parent: parent, readOnly: readOnly, preselectedProperty: property, preselectedInstance: instance));
        await ShowDialogAsync(dialog);
    }

    public async Task EditUserFieldsAsync(bool readOnly, string property)
    {
        var registry = FlowBlox.Core.Provider.FlowBloxRegistryProvider.GetRegistry();
        var dialog = new PropertyWindow(new FlowBlox.UICore.Views.PropertyWindowArgs(
            new FlowBlox.Core.Models.ObjectManager.UserFieldObjectManager(registry),
            readOnly: readOnly, deepCopy: false, canSave: false, preselectedProperty: property))
        {
            Height = 800
        };
        await ShowDialogAsync(dialog);
    }

    public async Task ShowInsightAsync(BaseFlowBlock flowBlock, bool output)
    {
        var resultBlock = flowBlock as FlowBlox.Core.Models.FlowBlocks.Base.BaseResultFlowBlock;
        var results = output ? resultBlock?.GridElementResult.Results : flowBlock.InputDatasets;
        var current = output ? resultBlock?.OutputDataset_CurrentlyProcessing : flowBlock.InputDataset_CurrentlyProcessing;
        if (results != null && current != null)
            await ShowDialogAsync(new InsightWindow(results, current));
    }

    public async Task ShowGenerationAsync(BaseFlowBlock flowBlock) =>
        await ShowDialogAsync(new GenerationView(flowBlock, log =>
            FlowBlox.UICore.Shared.Utilities.DesktopFileEditor.OpenUsingEditor(log.Message, $"{log.Timestamp}_{log.LogLevel}")));

    public async Task ShowLocalAISetupAsync(FlowBloxProject project, BaseFlowBlock flowBlock) =>
        await ShowDialogAsync(new LocalAISetupWindow(project, flowBlock));

    public async Task<bool> AssignFlowBlockNameAsync(BaseFlowBlock flowBlock)
    {
        while (true)
        {
            var dialog = new EditValueWindow(flowBlock.Name, false, false)
            {
                Title = string.Format(FlowBlox.UICore.Shared.Resources.ProjectPanelTexts.Get("AssignFlowBlockName_Title"),
                    FlowBlox.Core.Util.FlowBlocks.FlowBloxComponentHelper.GetDisplayName(flowBlock)),
                Description = FlowBlox.UICore.Shared.Resources.ProjectPanelTexts.Get("AssignFlowBlockName_Description"),
                SelectionStart = flowBlock.NamePrefix.Length,
                SelectionLength = flowBlock.Name.Length - flowBlock.NamePrefix.Length
            };
            if (!await ShowDialogAsync(dialog))
                return false;

            var previousName = flowBlock.Name;
            flowBlock.Name = dialog.GetValue();
            if (FlowBlox.Core.Util.ValidationUtil.ValidateProperty(flowBlock, nameof(BaseFlowBlock.Name), out var message))
                return true;

            flowBlock.Name = previousName;
            var messages = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<FlowBlox.UICore.Interfaces.IFlowBloxMessageBoxService>();
            await messages.ShowMessageBoxAsync(message,
                FlowBlox.UICore.Shared.Resources.ProjectPanelTexts.Get("Message_AssignFlowBlockNameInvalid_Title"),
                FlowBlox.UICore.Enums.FlowBloxMessageBoxTypes.Warning);
        }
    }
}

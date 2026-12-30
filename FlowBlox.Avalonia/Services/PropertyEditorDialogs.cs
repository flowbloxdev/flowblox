using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.Shared.Utilities;

namespace FlowBlox.AvaloniaDesktop.Services;

/// <summary>
/// Routes property, field and snippet dialogs through native owned windows.
/// </summary>
public sealed class PropertyEditorDialogs(IOwnerService owners) : IPropertyEditorDialogs, IPropertyObjectDialogs
{
    public async Task<bool> EditAsync(object instance, object parent, bool readOnly, bool isNew)
    {
        if (instance is Core.Models.Testing.FlowBloxTestDefinition definition)
        {
            if (Core.Provider.FlowBloxRegistryProvider.GetRegistry()?.GetStartFlowBlock() == null)
            {
                await Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<UICore.Interfaces.IFlowBloxMessageBoxService>()
                    .ShowMessageBoxAsync(
                        Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("StartFlowBlockRequired", typeof(UICore.Resources.ClassResources.TestDefinitionViewFactory)),
                        Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("ViewCannotBeCreatedTitle", typeof(UICore.Resources.ClassResources.WpfPropertyWindowProvider)),
                        FlowBloxMessageBoxTypes.Information);
                return false;
            }
            return await NativeDialogHost.ShowAsync(new UICore.Avalonia.Views.TestDefinitionView(
                definition, parent as Core.Models.FlowBlocks.Base.BaseFlowBlock, readOnly), owners);
        }
        return await NativeDialogHost.ShowAsync(new UICore.Avalonia.Views.PropertyWindow(
            new UICore.Views.PropertyWindowArgs(instance, parent: parent, readOnly: readOnly, isNew: isNew)), owners);
    }

    public Task<bool> ConfirmDeleteAsync(Core.Models.Deletion.DeletionReport report) =>
        Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<IManagedObjectDialogs>().ConfirmDeleteAsync(report);

    public async Task<bool> SelectFieldAsync(object target, PropertyInfo property, object parent, IPropertyTextEditor textEditor)
    {
        var args = FieldSelectionArguments.CreateFieldSelectionWindowArgs(target, property.GetCustomAttribute<FlowBloxFieldSelectionAttribute>(), parent);
        if (textEditor == null)
        {
            args.SelectionMode = FieldSelectionMode.Fields;
            args.MultiSelect = false;
        }
        var dialog = new UICore.Avalonia.Views.FieldSelectionWindow(args);
        if (!await NativeDialogHost.ShowAsync(dialog, owners) || dialog.Result == null)
            return false;

        var result = dialog.Result;
        if (textEditor == null)
        {
            var field = result.SelectedFields.FirstOrDefault();
            if (field == null || target is not FlowBloxReactiveObject reactiveTarget)
                return false;
            reactiveTarget.SetPropertySelectedField(property.Name, field);
            FlowBlockHelper.ApplyFieldSelectionRequiredOption(target, new[] { field }, result.IsRequired);
        }
        else
        {
            switch (result.SelectionMode)
            {
                case FieldSelectionMode.Fields:
                    FlowBlockHelper.ApplyFieldSelectionRequiredOption(target, result.SelectedFields, result.IsRequired);
                    PropertyTextInsertion.ApplyFieldElementsToTextBox(result.SelectedFields, textEditor);
                    break;
                case FieldSelectionMode.ProjectProperties:
                    PropertyTextInsertion.ApplyProjectPropertyElementsToTextBox(result.SelectedProjectProperties, textEditor);
                    break;
                case FieldSelectionMode.Options:
                    PropertyTextInsertion.ApplyOptionElementsToTextBox(result.SelectedOptions, textEditor);
                    break;
                case FieldSelectionMode.InputFiles:
                    PropertyTextInsertion.ApplyInputFileElementsToTextBox(result.SelectedInputFiles, textEditor);
                    break;
                case FieldSelectionMode.Vault:
                    PropertyTextInsertion.ApplyFieldDefinitionsToTextBox(result.SelectedVaultReferences, textEditor);
                    break;
                default:
                    PropertyTextInsertion.ApplyGenerationStrategyDataElementsToTextBox(result.SelectedGenerationStrategyData, textEditor);
                    break;
            }
            textEditor.Focus();
        }
        return true;
    }

    public async Task<bool> SelectToolboxAsync(string category, IPropertyTextEditor textEditor)
    {
        var dialog = new UICore.Avalonia.Views.ToolboxWindow(true, category);
        if (!await NativeDialogHost.ShowAsync(dialog, owners) || dialog.SelectedToolboxElement == null)
            return false;
        textEditor.Text = dialog.SelectedToolboxElement.Content;
        textEditor.Focus();
        return true;
    }
}

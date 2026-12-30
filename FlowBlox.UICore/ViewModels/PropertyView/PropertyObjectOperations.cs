using System.ComponentModel.DataAnnotations;
using System.Reflection;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Deletion;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Factory.Base;
using FlowBlox.UICore.Shared.Interfaces;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.Avalonia.ViewModels.PropertyView;

/// <summary>
/// Retains the original creation, registry lifecycle and staged deletion algorithms.
/// Only type selection and editor presentation cross the asynchronous host boundary.
/// </summary>
public sealed class PropertyObjectOperations(PropertyEditorDescriptor editor) :
    PropertyViewControlFactoryBase(editor.Property, editor.Target, editor.IsReadOnly)
{
    private IPropertyObjectDialogs Dialogs => FlowBloxServiceLocator.Instance.GetService<IPropertyObjectDialogs>();
    public bool CanMutate => !editor.IsDisposed && !editor.IsReadOnly && ReferenceEquals(_registry, FlowBloxRegistryProvider.GetRegistry());

    public async Task<object?> CreateAsync(Type type, bool editFirst)
    {
        if (!CanMutate)
            return null;
        var types = ResolveCreatableTypes(type);
        if (types.Count == 0)
            throw new InvalidOperationException("No creatable type could be determined.");
        Type? selected = types.Count == 1 ? types[0] : null;
        if (types.Count > 1)
        {
            var selection = new GenericSelectionHandler<Type>(types,
                candidate => FlowBloxResourceUtil.GetDisplayName(candidate.GetCustomAttribute<DisplayAttribute>()) ?? candidate.Name);
            var result = await FlowBloxServiceLocator.Instance.GetService<IGenericSelectionDialogService>()
                .ShowAsync(PropertyAssociationTexts.Get("SelectionDialog_Title"), PropertyAssociationTexts.Get("SelectionDialog_Message"), selection);
            selected = result?.Value as Type;
        }
        if (!CanMutate || selected == null)
            return null;
        var instance = CreateAndRegisterInstance(selected);
        if (editFirst && !await Dialogs.EditAsync(instance, _target, false, true))
        {
            DeleteInstance(instance);
            return null;
        }
        if (!CanMutate)
            return null;
        return instance;
    }

    public async Task<bool> EditAsync(object instance)
    {
        if (editor.IsDisposed)
            return false;
        var result = await Dialogs.EditAsync(instance, _target, editor.IsReadOnly, false);
        if (!result || !CanMutate)
            return false;
        Touch();
        return true;
    }

    public async Task<bool> DeleteAsync(object instance, Action unlink)
    {
        if (!CanMutate || !await ConfirmDeletionAsync(instance, Dialogs.ConfirmDeleteAsync) || !CanMutate)
            return false;
        unlink();
        DeleteInstance(instance);
        return true;
    }

    public void Touch()
    {
        FlowBloxComponentHelper.RaisePropertyChanged(_target, _property.Name);
        editor.ReportChange();
    }

    protected override Type? GetExplicitItemFactoryType(Type type) => _associationAttribute.ItemFactory;

    protected override object? GetCreationParent() => editor.Parent;

}

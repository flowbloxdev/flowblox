using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.ViewModels.PropertyView;
using FlowBlox.UICore.Views;
using System.Windows;
using WpfPropertyWindowProviderResources = FlowBlox.UICore.Resources.ClassResources.WpfPropertyWindowProvider;

namespace FlowBlox.UICore.Factory.PropertyView
{
    public static class WpfPropertyWindowProvider
    {
        public static bool CreatePropertyWindowAndShowDialog(Window owner, object target, object instance, bool readOnly, bool isNew = false)
        {
            try
            {
                var dialog = CreateDialog(target, instance, readOnly, isNew, out var message);
                if (dialog == null)
                {
                    ShowViewCannotBeCreatedMessage(message);
                    return false;
                }
                dialog.WindowStartupLocation = WindowStartupLocation.CenterOwner;
                dialog.Owner = owner;
                return dialog.ShowDialog() == true;
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Exception(ex);
                ShowViewCreationErrorMessage();
                return false;
            }
        }

        private static IPropertyWindowViewFactory GetPropertyWindowViewFactoryForType(Type instanceType)
        {
            var propertyWindowViewFactories = FlowBloxServiceLocator.Instance.GetServices<IPropertyWindowViewFactory>();
            return propertyWindowViewFactories.FirstOrDefault(x => x.SupportsType(instanceType));
        }

        public static Window CreateDialog(
            object target,
            object instance,
            bool readOnly,
            bool isNew,
            out string message)
        {
            message = null;
            var factory = GetPropertyWindowViewFactoryForType(instance.GetType());
            if (factory != null && !factory.CanCreate(instance, target, readOnly, out message))
                return null;
            var dialog = factory?.Create(instance, target, readOnly)
                ?? new PropertyWindow(new PropertyWindowArgs(instance, parent: target, readOnly: readOnly, isNew: isNew));
            MarkDialogAsDirtyIfNew(dialog, isNew);
            return dialog;
        }

        private static void ShowViewCreationErrorMessage()
        {
            FlowBloxServiceLocator.Instance
                .GetService<IFlowBloxMessageBoxService>()
                ?.ShowMessageBox(
                    FlowBloxResourceUtil.GetLocalizedString(
                        nameof(WpfPropertyWindowProviderResources.ViewCreationErrorMessage),
                        typeof(WpfPropertyWindowProviderResources)),
                    FlowBloxResourceUtil.GetLocalizedString(
                        nameof(WpfPropertyWindowProviderResources.ViewCreationErrorTitle),
                        typeof(WpfPropertyWindowProviderResources)),
                    FlowBloxMessageBoxTypes.Error);
        }

        private static void ShowViewCannotBeCreatedMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return;

            FlowBloxServiceLocator.Instance
                .GetService<IFlowBloxMessageBoxService>()
                ?.ShowMessageBox(
                    message,
                    FlowBloxResourceUtil.GetLocalizedString(
                        nameof(WpfPropertyWindowProviderResources.ViewCannotBeCreatedTitle),
                        typeof(WpfPropertyWindowProviderResources)),
                    FlowBloxMessageBoxTypes.Information);
        }

        private static void MarkDialogAsDirtyIfNew(object dialog, bool isNew)
        {
            if (!isNew || dialog == null)
                return;

            if (dialog is PropertyWindow propertyWindow &&
                propertyWindow.DataContext is PropertyWindowViewModel propertyWindowViewModel)
            {
                if (propertyWindowViewModel.PropertyViewModel != null)
                    propertyWindowViewModel.PropertyViewModel.IsDirty = true;
                return;
            }

            if (dialog is TestDefinitionView testDefinitionView &&
                testDefinitionView.DataContext is TestDefinitionViewModel testDefinitionViewModel)
            {
                testDefinitionViewModel.IsDirty = true;
                return;
            }

            if (dialog is not FrameworkElement frameworkElement ||
                frameworkElement.DataContext == null)
                return;

            var dataContext = frameworkElement.DataContext;
            var isDirtyProperty = dataContext.GetType().GetProperty(nameof(PropertyViewModel.IsDirty));
            if (isDirtyProperty?.CanWrite == true &&
                isDirtyProperty?.PropertyType == typeof(bool))
            {
                isDirtyProperty.SetValue(dataContext, true);
            }
        }
    }
}

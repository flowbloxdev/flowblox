using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.ViewModels.PropertyView;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace FlowBlox.UICore.Resolver
{
    /// <summary>
    /// Resolves annotation metadata once for both presentation frameworks.
    /// Concrete resolvers provide controls or native editor descriptors.
    /// </summary>
    public abstract class PropertyControlResolverBase
    {
        public PropertyControlViewModel Resolve(
            PropertyInfo property,
            object target,
            bool contextIsReadOnly,
            object preselectedInstance,
            PropertyControlBindingContext bindingContext)
        {
            if (property == null)
                throw new ArgumentNullException(nameof(property));

            if (target == null)
                throw new ArgumentNullException(nameof(target));

            var displayAttribute = property.GetCustomAttribute<DisplayAttribute>();
            var uiAttribute = property.GetFlowBloxUIAttribute();

            if (displayAttribute == null || !uiAttribute.Visible)
                return null;

            var displayName = FlowBloxResourceUtil.GetDisplayName(displayAttribute, false) ?? property.Name;

            string description = default;
            if (!string.IsNullOrEmpty(displayAttribute?.Description) && displayAttribute?.ResourceType != null)
                description = FlowBloxResourceUtil.GetLocalizedString(displayAttribute.Description, displayAttribute.ResourceType);

            var readOnly = contextIsReadOnly ||
                uiAttribute?.ReadOnly == true ||
                !property.CanWrite;

            bool isActive = true;
            var activationAttr = property.GetCustomAttribute<ActivationConditionAttribute>();
            if (activationAttr != null)
                isActive = activationAttr.IsActive(target);

            var labelSettings = GetLabelSettings(property, displayName, uiAttribute);

            var propertyControlViewModel = CreateViewModel();
            propertyControlViewModel.PropertyName = property.Name;
            propertyControlViewModel.Target = target;
            propertyControlViewModel.UseLabel = labelSettings.UseLabel;
            propertyControlViewModel.Label = labelSettings.LabelText;
            propertyControlViewModel.Value = property.GetValue(target);
            propertyControlViewModel.ValueType = property.PropertyType;
            propertyControlViewModel.IsEnabled = !FlowBlockUIAttributeHelper.IsDynamicallyReadOnly(target, uiAttribute);
            propertyControlViewModel.IsActive = isActive;
            propertyControlViewModel.Maximize = uiAttribute?.Maximize == true;
            propertyControlViewModel.TooltipText = description;

            propertyControlViewModel.Control = CreateEditor(
                property, target, displayName, uiAttribute, readOnly, preselectedInstance, propertyControlViewModel);

            bindingContext.Register(property, propertyControlViewModel);

            return propertyControlViewModel;
        }

        private (bool UseLabel, string LabelText) GetLabelSettings(
            PropertyInfo property,
            string displayName,
            FlowBloxUIAttribute uiAttribute)
        {
            // If DisplayLabel is explicitly set to false, never show a label.
            bool displayLabel = uiAttribute.DisplayLabel;
            if (!displayLabel)
                return (false, string.Empty);

            return (true, displayName);
        }

        protected virtual PropertyControlViewModel CreateViewModel() => new PropertyControlViewModel();

        protected abstract object CreateEditor(
            PropertyInfo property,
            object target,
            string displayName,
            FlowBloxUIAttribute uiAttribute,
            bool readOnly,
            object preselectedInstance,
            PropertyControlViewModel propertyControlViewModel);
    }
}

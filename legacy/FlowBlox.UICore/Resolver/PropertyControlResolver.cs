using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Factory.PropertyView;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.PropertyView.Resolver;
using FlowBlox.UICore.ViewModels.PropertyView;
using FlowBlox.UICore.Utilities;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace FlowBlox.UICore.Resolver
{
    public class PropertyControlResolver : PropertyControlResolverBase
    {
        private Window _window;
        private readonly object _parent;
        private TextBoxWithOptionalButtonsCreator _textBoxWithOptionalButtonsCreator;
        private SimplePropertyInputControlWithOptionalButtonsCreator _simplePropertyInputControlWithOptionalButtonsCreator;

        public PropertyControlResolver(Window window, object parent = null, bool isGridCell = false)
        {
            this._window = window;
            this._parent = parent;
            this._textBoxWithOptionalButtonsCreator = new TextBoxWithOptionalButtonsCreator(window, parent);
            this._simplePropertyInputControlWithOptionalButtonsCreator = new SimplePropertyInputControlWithOptionalButtonsCreator(window, parent, isGridCell);
        }

        public new WpfPropertyControlViewModel Resolve(
            PropertyInfo property,
            object target,
            bool contextIsReadOnly,
            object preselectedInstance,
            PropertyControlBindingContext bindingContext) =>
            (WpfPropertyControlViewModel)base.Resolve(property, target, contextIsReadOnly, preselectedInstance, bindingContext);

        protected override PropertyControlViewModel CreateViewModel() => new WpfPropertyControlViewModel();

        protected override object CreateEditor(
            PropertyInfo property,
            object target,
            string displayName,
            FlowBloxUIAttribute uiAttribute,
            bool readOnly,
            object preselectedInstance,
            PropertyControlViewModel propertyControlViewModel)
        {
            var controlResult = CreateControl(property, target, displayName, uiAttribute, readOnly, preselectedInstance);
            propertyControlViewModel.NestedTransaction = controlResult.PropertyViewControlFactory as IPropertyViewNestedTransaction;
            if (controlResult.PropertyViewControlFactory != null)
            {
                controlResult.PropertyViewControlFactory.AssociationBeforeLink += propertyControlViewModel.RelayAssociationBeforeLink;

                if (propertyControlViewModel.NestedTransaction != null)
                {
                    controlResult.PropertyViewControlFactory.PropertyChanged += (_, e) =>
                    {
                        if (e.PropertyName == nameof(IPropertyViewNestedTransaction.HasPendingChanges))
                            propertyControlViewModel.HasChanges = propertyControlViewModel.NestedTransaction.HasPendingChanges;
                    };
                }
            }

            return controlResult.FrameworkElement;
        }

        internal PropertyControlWithFactoryResult CreateControl(
            PropertyInfo property, 
            object target, 
            string displayName,
            FlowBloxUIAttribute uiAttribute, 
            bool readOnly, 
            object preselectedInstance)
        {
            var binding = new Binding(property.Name)
            {
                Source = target,
                Mode = readOnly ? BindingMode.OneWay : BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                ValidatesOnDataErrors = true,
                ValidatesOnExceptions = true
            };

            var factoryType = property.GetFlowBloxUIFactory();
            var useDefaultEnumEditor = EnumHelper.IsEnumType(property)
                && string.IsNullOrWhiteSpace(property.GetFlowBloxItemsSourceAttribute().Method)
                && property.GetCustomAttribute<FlowBloxComboBoxAttribute>() == null;

            if (factoryType == UIFactory.ComboBox && !useDefaultEnumEditor)
            {
                var factory = new ComboBoxControlFactory(_window, property, target, _parent, readOnly);
                if (FlowBloxFieldSelection.SupportsScalar(property.PropertyType))
                {
                    return new PropertyControlWithFactoryResult(
                        _simplePropertyInputControlWithOptionalButtonsCreator.CreateSimplePropertyInputControlWithOptionalButtons(
                            property,
                            target,
                            uiAttribute,
                            binding,
                            readOnly,
                            factory.Create()));
                }

                return new PropertyControlWithFactoryResult(factory.Create());
            }

            if (FlowBloxFieldSelection.SupportsScalar(property.PropertyType))
            {
                return new PropertyControlWithFactoryResult(
                    _simplePropertyInputControlWithOptionalButtonsCreator.CreateSimplePropertyInputControlWithOptionalButtons(
                        property,
                        target,
                        uiAttribute,
                        binding,
                        readOnly));
            }

            if (factoryType == UIFactory.Association)
            {
                AssociationControlFactory associationControlFactory = new AssociationControlFactory(_window, property, target, readOnly, _parent);
                return new PropertyControlWithFactoryResult(associationControlFactory.Create(), associationControlFactory);
            }

            if (factoryType == UIFactory.GridView)
            {
                DataGridFactory dataGridFactory = new DataGridFactory(_window, property, target, readOnly, _parent);
                dataGridFactory.SetPreselectedInstance(preselectedInstance);
                return new PropertyControlWithFactoryResult(dataGridFactory.Create(), dataGridFactory);
            }

            if (factoryType == UIFactory.ListView)
            {
                ListViewFactory listViewFactory = new ListViewFactory(_window, property, target, readOnly, _parent);
                listViewFactory.SetPreselectedInstance(preselectedInstance);
                return new PropertyControlWithFactoryResult(listViewFactory.Create(), listViewFactory);
            }

            if (factoryType == UIFactory.ListViewSplitMode)
            {
                ListViewSplitModeFactory listViewSplitModeFactory = new ListViewSplitModeFactory(_window, property, target, readOnly, _parent);
                return new PropertyControlWithFactoryResult(listViewSplitModeFactory.Create(), listViewSplitModeFactory);
            }

            return new PropertyControlWithFactoryResult(
                _textBoxWithOptionalButtonsCreator
                    .CreateTextBoxWithOptionalButtons(property, target, displayName, uiAttribute, binding, readOnly));
        }

    }
}

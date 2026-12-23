using FlowBlox.Core.Extensions;
using System.Collections;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.PropertyView.Resolver;
using FlowBlox.UICore.Resolver;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.Factory.PropertyView
{
    /// <summary>
    /// Attribute-driven selection and scalar suggestion editors for property views and grid cells.
    /// </summary>
    public sealed class ComboBoxControlFactory
    {
        private readonly Window _window;
        private readonly PropertyInfo _property;
        private readonly object _target;
        private readonly object _parent;
        private readonly bool _readOnly;
        private readonly FlowBloxUIAttribute _ui;
        private readonly FlowBloxItemsSourceAttribute _itemsSource;
        private readonly FlowBloxComboBoxAttribute _combo;
        private readonly FlowBloxTextBoxAttribute _text;

        public ComboBoxControlFactory(
            Window window,
            PropertyInfo property,
            object target,
            object parent,
            bool readOnly)
        {
            _window = window;
            _property = property;
            _target = target;
            _parent = parent;
            _readOnly = readOnly;
            _ui = property.GetFlowBloxUIAttribute();
            _itemsSource = property.GetFlowBloxItemsSourceAttribute();
            _combo = property.GetCustomAttribute<FlowBloxComboBoxAttribute>() ?? new FlowBloxComboBoxAttribute();
            _text = property.GetCustomAttribute<FlowBloxTextBoxAttribute>();
        }

        public FrameworkElement Create()
        {
            var host = new ContentControl
            {
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                VerticalContentAlignment = VerticalAlignment.Stretch
            };
            var mode = ResolveMode();
            var password = IsPassword();
            var required = SelectionItemsSourceResolver.IsRequired(_property, _target);
            var dynamicallyReadOnly = FlowBlockUIAttributeHelper.IsDynamicallyReadOnly(_target, _ui);
            var statusMember = ResolveStatusMember();
            var statusDependencies = statusMember?.GetCustomAttribute<DependsOnPropertyAttribute>()?.GetMemberNames().ToArray() ?? [];
            SelectionDropDownControl statusSelector = null;
            INotifyCollectionChanged observedItems = null;

            void ItemsChanged(object sender, NotifyCollectionChangedEventArgs args) => Refresh();

            void Refresh()
            {
                if (observedItems != null)
                    CollectionChangedEventManager.RemoveHandler(observedItems, ItemsChanged);
                mode = ResolveMode();
                password = IsPassword();
                required = SelectionItemsSourceResolver.IsRequired(_property, _target);
                dynamicallyReadOnly = FlowBlockUIAttributeHelper.IsDynamicallyReadOnly(_target, _ui);
                var source = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(
                    _target, _parent, _itemsSource?.Method);
                var rawItems = source?.Method?.Invoke(source.InvocationTarget, null) as IEnumerable;
                observedItems = rawItems as INotifyCollectionChanged;
                if (host.IsLoaded && observedItems != null)
                    CollectionChangedEventManager.AddHandler(observedItems, ItemsChanged);
                var valueType = Nullable.GetUnderlyingType(_property.PropertyType) ?? _property.PropertyType;
                var items = valueType.IsEnum && string.IsNullOrWhiteSpace(_itemsSource?.Method)
                    ? EnumerationDropDown.CreateItems(valueType, !required && Nullable.GetUnderlyingType(_property.PropertyType) != null)
                    : CreateItems(rawItems, required);
                host.Content = BuildEditor(mode, password, items, statusMember, out statusSelector);
                TextBoxWithOptionalButtonsCreator.RestoreActionButton(host);
            }

            void ModelChanged(object sender, PropertyChangedEventArgs args)
            {
                if (mode != ResolveMode() || password != IsPassword()
                    || required != SelectionItemsSourceResolver.IsRequired(_property, _target)
                    || dynamicallyReadOnly != FlowBlockUIAttributeHelper.IsDynamicallyReadOnly(_target, _ui)
                    || args.PropertyName == _itemsSource?.Dependency)
                {
                    Refresh();
                    return;
                }

                if (ReferenceEquals(sender, _target) && (args.PropertyName == _property.Name || statusDependencies.Contains(args.PropertyName)))
                    statusSelector?.GetBindingExpression(SelectionDropDownControl.StatusProperty)?.UpdateTarget();
            }

            void Subscribe(object model, bool add)
            {
                if (model is not INotifyPropertyChanged observable)
                    return;
                PropertyChangedEventManager.RemoveHandler(observable, ModelChanged, string.Empty);
                if (add)
                    PropertyChangedEventManager.AddHandler(observable, ModelChanged, string.Empty);
            }

            host.Loaded += (_, _) =>
            {
                Subscribe(_target, true);
                if (!ReferenceEquals(_target, _parent))
                    Subscribe(_parent, true);
                Refresh();
            };
            host.Unloaded += (_, _) =>
            {
                Subscribe(_target, false);
                Subscribe(_parent, false);
                if (observedItems != null)
                    CollectionChangedEventManager.RemoveHandler(observedItems, ItemsChanged);
            };
            Refresh();
            return host;
        }

        private PropertyInfo ResolveStatusMember()
        {
            if (string.IsNullOrWhiteSpace(_combo.StatusMemberName))
                return null;

            var member = _target.GetType().GetProperty(_combo.StatusMemberName, BindingFlags.Public | BindingFlags.Instance);
            if (member?.PropertyType != typeof(FlowBloxComboBoxStatus) || 
                member.GetMethod?.IsPublic != true || 
                member.GetIndexParameters().Length != 0)
            {
                throw new InvalidOperationException($"Combo box status member '{_combo.StatusMemberName}' must be a readable {nameof(FlowBloxComboBoxStatus)} property.");
            }
                
            return member;
        }

        private DropDownMode ResolveMode()
        {
            if (!PropertyTypeHelper.IsSimpleType(_property.PropertyType))
                return DropDownMode.SelectionOnly;

            var text = _property.GetValue(_target) as string;
            if (_property.PropertyType == typeof(string) && !string.IsNullOrWhiteSpace(text)
                && FlowBlox.Core.Models.Components.FieldElement.IsFullyQualifiedName(text))
                return DropDownMode.Suggestion;

            return ResolveMethodValue(_combo.DropDownModeMethod, _combo.DropDownMode);
        }

        private bool IsPassword() => ResolveMethodValue(_text?.IsPasswordMethod, _text?.IsPassword ?? false);

        private T ResolveMethodValue<T>(string methodName, T fallback)
        {
            if (string.IsNullOrWhiteSpace(methodName))
                return fallback;
            var resolution = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(_target, _parent, methodName);
            if (resolution?.Method == null || resolution.Method.GetParameters().Length != 0
                || resolution.Method.Invoke(resolution.InvocationTarget, null) is not T value)
                throw new InvalidOperationException($"Selection configuration method '{methodName}' must be parameterless and return {typeof(T).Name}.");
            return value;
        }

        private IReadOnlyList<SelectionDropDown.Item> CreateItems(IEnumerable source, bool required)
        {
            var items = new List<SelectionDropDown.Item>();
            if (!required && (!_property.PropertyType.IsValueType || Nullable.GetUnderlyingType(_property.PropertyType) != null))
                items.Add(new SelectionDropDown.Item(string.Empty, null, null));
            foreach (var item in source ?? Array.Empty<object>())
            {
                if (item == null)
                    continue;
                var value = ReadMember(item, _combo.SelectionValueMember);
                if (value == null && required)
                    continue;
                var display = ReadMember(item, _itemsSource?.DisplayMember)?.ToString();
                if (string.IsNullOrWhiteSpace(display))
                    display = item.ToString();
                items.Add(new SelectionDropDown.Item(display, value, null));
            }
            return items;
        }

        private static object ReadMember(object item, string path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return item;
            object value = item;
            foreach (var name in path.Split('.'))
            {
                if (value == null)
                    return null;
                var property = value.GetType().GetProperty(name)
                    ?? throw new InvalidOperationException($"Selection member '{path}' was not found.");
                value = property.GetValue(value);
            }
            return value;
        }

        private FrameworkElement BuildEditor(
            DropDownMode mode,
            bool password,
            IReadOnlyList<SelectionDropDown.Item> items,
            PropertyInfo statusMember,
            out SelectionDropDownControl statusSelector)
        {
            statusSelector = null;
            var readOnly = _readOnly || FlowBlockUIAttributeHelper.IsDynamicallyReadOnly(_target, _ui);
            if (readOnly && statusMember == null && !PropertyTypeHelper.IsSimpleType(_property.PropertyType))
            {
                var displayPath = _property.Name;
                if (!string.IsNullOrWhiteSpace(_itemsSource?.DisplayMember))
                    displayPath += "." + _itemsSource.DisplayMember;
                var display = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
                display.SetBinding(TextBlock.TextProperty, new Binding(displayPath)
                {
                    Source = _target,
                    Mode = BindingMode.OneWay
                });
                return display;
            }

            var binding = new Binding(_property.Name)
            {
                Source = _target,
                Mode = readOnly ? BindingMode.OneWay : BindingMode.TwoWay,
                UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged,
                ValidatesOnDataErrors = true,
                ValidatesOnExceptions = true
            };
            FrameworkElement editor = null;
            var hasChoices = items.Any(item => item.Value != null);
            if (password || mode == DropDownMode.Suggestion)
            {
                editor = new TextBoxWithOptionalButtonsCreator(_window, _parent).CreateTextBoxWithOptionalButtons(
                    _property, _target, _property.Name, _ui, binding, readOnly, password);
                if (password || !hasChoices)
                    return editor;
            }

            var selector = new SelectionDropDownControl
            {
                ItemsSource = items,
                IsSuggestion = mode == DropDownMode.Suggestion,
                IsHitTestVisible = !readOnly || statusMember != null,
                IsEnabled = !readOnly || statusMember == null,
                Focusable = !readOnly,
                IsTabStop = !readOnly
            };
            PropertyEditorBinding.Bind(selector, SelectionDropDownControl.SelectedValueProperty, binding, _target, _property.Name);
            if (statusMember != null)
            {
                selector.SetBinding(SelectionDropDownControl.StatusProperty, new Binding(statusMember.Name)
                {
                    Source = _target,
                    Mode = BindingMode.OneWay
                });
                statusSelector = selector;
            }
            var border = new Border { Child = selector };
            border.SetResourceReference(FrameworkElement.StyleProperty, "PropertyView.EditorContainerStyle");
            if (editor == null)
            {
                if (_property.PropertyType == typeof(string) && FlowBloxFieldSelection.Supports(_property))
                {
                    return new TextBoxWithOptionalButtonsCreator(_window, _parent).CreateTextBoxWithOptionalButtons(
                        _property, _target, _property.Name, _ui, binding, readOnly, password, border);
                }

                return border;
            }
            border.Margin = new Thickness(0, 0, 0, 4);
            var panel = new DockPanel();
            DockPanel.SetDock(border, Dock.Top);
            panel.Children.Add(border);
            panel.Children.Add(editor);
            return panel;
        }
    }
}

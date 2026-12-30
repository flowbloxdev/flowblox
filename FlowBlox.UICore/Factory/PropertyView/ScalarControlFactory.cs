using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Controls.Primitives;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Shared.PropertyView;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Builds native scalar editors bound to the explicit, validated commit adapter.
/// </summary>
public static class ScalarControlFactory
{
    public static bool Supports(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(string) || type == typeof(bool) || type.IsEnum
            || type == typeof(int) || type == typeof(long) || type == typeof(float)
            || type == typeof(double) || type == typeof(DateTime)
            || System.ComponentModel.TypeDescriptor.GetConverter(type).CanConvertFrom(typeof(string));
    }

    public static Control Create(PropertyEditorDescriptor editor)
    {
        var type = Nullable.GetUnderlyingType(editor.Property.PropertyType) ?? editor.Property.PropertyType;
        if (type.IsEnum)
            return ComboBoxControlFactory.CreateEnum(editor, type);
        if (type == typeof(bool))
        {
            ToggleButton toggle = Nullable.GetUnderlyingType(editor.Property.PropertyType) != null
                ? new CheckBox { IsThreeState = true }
                : new ToggleSwitch
                {
                    OnContent = PropertyScalarTexts.Get("ToggleSwitch_OnContent"),
                    OffContent = PropertyScalarTexts.Get("ToggleSwitch_OffContent")
                };
            toggle.VerticalAlignment = VerticalAlignment.Center;
            toggle.MinHeight = 28;
            toggle.Bind(ToggleButton.IsCheckedProperty, Binding(editor.Value, nameof(PropertyEditorValue.Value)));
            toggle.Bind(Control.IsEnabledProperty, new Binding(nameof(PropertyEditorValue.IsReadOnly))
            {
                Source = editor.Value,
                Converter = new global::Avalonia.Data.Converters.FuncValueConverter<bool, bool>(value => !value)
            });
            return toggle;
        }
        if (type == typeof(DateTime))
        {
            var calendar = new CalendarDatePicker { HorizontalAlignment = HorizontalAlignment.Stretch };
            calendar.Bind(CalendarDatePicker.SelectedDateProperty, Binding(editor.Value, nameof(PropertyEditorValue.Value)));
            calendar.IsEnabled = !editor.IsReadOnly;
            return calendar;
        }
        return CreateText(editor);
    }

    public static Control CreateText(PropertyEditorDescriptor editor, bool? passwordOverride = null)
    {
        var textAttribute = editor.Property.GetCustomAttribute<FlowBloxTextBoxAttribute>();
        if (textAttribute?.IsCodingMode == true && !(passwordOverride ?? IsPassword(editor, textAttribute)))
            return new AvaloniaEditTextBoxFactory(editor, textAttribute);
        TextBox textBox = (passwordOverride ?? IsPassword(editor, textAttribute)) || !string.IsNullOrWhiteSpace(textAttribute?.IsPasswordMethod)
            ? new FlowBlox.UICore.Avalonia.Views.PasswordValueEditor()
            : new TextBox();
        textBox.HorizontalAlignment = HorizontalAlignment.Stretch;
        textBox.Bind(TextBox.TextProperty, Binding(editor.Value, nameof(PropertyEditorValue.Text)));
        textBox.Bind(TextBox.IsReadOnlyProperty, new Binding(nameof(PropertyEditorValue.IsReadOnly)) { Source = editor.Value });
        ApplyTextSettings(textBox, editor, textAttribute, passwordOverride);
        return textBox;
    }

    public static void ApplyTextSettings(TextBox textBox, PropertyEditorDescriptor editor, FlowBloxTextBoxAttribute? settings, bool? passwordOverride = null)
    {
        var multiline = IsMultiline(editor, settings);
        var password = passwordOverride ?? IsPassword(editor, settings);
        textBox.PasswordChar = password ? '\u25cf' : '\0';
        textBox.AcceptsReturn = multiline;
        textBox.TextWrapping = multiline ? global::Avalonia.Media.TextWrapping.Wrap : global::Avalonia.Media.TextWrapping.NoWrap;
        textBox.MinHeight = multiline ? 90 : 0;
    }

    public static bool IsMultiline(PropertyEditorDescriptor editor, FlowBloxTextBoxAttribute? settings)
    {
        if (string.IsNullOrWhiteSpace(settings?.IsMultilineMember))
            return settings?.MultiLine == true;
        var member = editor.Target.GetType().GetProperty(settings.IsMultilineMember);
        if (member?.PropertyType != typeof(bool))
            throw new InvalidOperationException($"Multiline member '{settings.IsMultilineMember}' must be a boolean property.");
        return (bool)member.GetValue(editor.Target)!;
    }

    public static bool IsPassword(PropertyEditorDescriptor editor, FlowBloxTextBoxAttribute? settings)
    {
        if (string.IsNullOrWhiteSpace(settings?.IsPasswordMethod))
            return settings?.IsPassword == true;
        var method = editor.Target.GetType().GetMethod(settings.IsPasswordMethod);
        if (method?.ReturnType != typeof(bool) || method.GetParameters().Length != 0)
            throw new InvalidOperationException($"Password method '{settings.IsPasswordMethod}' must return bool without parameters.");
        return (bool)method.Invoke(editor.Target, null)!;
    }

    internal static Binding Binding(PropertyEditorValue value, string path) => new(path)
    {
        Source = value,
        Mode = BindingMode.TwoWay,
        UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged
    };
}

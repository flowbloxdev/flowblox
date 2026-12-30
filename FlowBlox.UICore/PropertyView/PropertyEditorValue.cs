using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Reflection;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Shared.Utilities;

namespace FlowBlox.UICore.Shared.PropertyView;

/// <summary>
/// Separates an editor's draft from model refresh. Only a successful, unequal user
/// write reports a commit. Invalid input stays visible without corrupting the model.
/// </summary>
public sealed class PropertyEditorValue : INotifyPropertyChanged, INotifyDataErrorInfo, IDisposable
{
    private readonly Action<Action> _dispatch;
    private readonly bool _readOnly;
    private object _value;
    private string _text;
    private string _error;
    private bool _writing;
    private bool _modelNotified;
    private bool _conversionError;
    private bool _disposed;
    private INotifyPropertyChanged _observedValue;
    private FieldElement _observedField;

    public PropertyEditorValue(PropertyInfo property, object target, bool readOnly, Action<Action> dispatch = null)
    {
        Property = property ?? throw new ArgumentNullException(nameof(property));
        Target = target ?? throw new ArgumentNullException(nameof(target));
        _readOnly = readOnly || property.SetMethod?.IsPublic != true;
        _dispatch = dispatch ?? UiDispatch.Capture();
        Refresh();
        if (target is INotifyPropertyChanged observable)
            observable.PropertyChanged += ModelChanged;
    }

    public PropertyInfo Property { get; }
    public object Target { get; }
    public Func<bool> ReadOnlyGuard { get; set; }
    public bool IsReadOnly => _readOnly || ReadOnlyGuard?.Invoke() == true || FlowBlockUIAttributeHelper.IsDynamicallyReadOnly(Target, Property.GetFlowBloxUIAttribute());
    public bool HasErrors => !string.IsNullOrEmpty(_error);

    public object Value
    {
        get => _value;
        set => Commit(value, false);
    }

    public string Text
    {
        get => _text;
        set => Commit(value, true);
    }

    public event PropertyChangedEventHandler PropertyChanged;
    public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged;
    public event EventHandler Committed;
    public event EventHandler ModelRefreshed;

    public IEnumerable GetErrors(string propertyName) => HasErrors && (string.IsNullOrEmpty(propertyName)
        || propertyName == nameof(Value) || propertyName == nameof(Text)) ? new[] { _error } : Array.Empty<string>();

    private void Commit(object input, bool fromText)
    {
        if (_disposed || _writing)
            return;
        if (IsReadOnly)
        {
            Refresh();
            return;
        }

        _value = input;
        if (fromText)
            _text = input as string ?? string.Empty;
        try
        {
            var value = ConvertValue(input);
            _conversionError = false;
            SetError(null);
            if (Equals(Property.GetValue(Target), value))
            {
                ValidateCurrentValue();
                return;
            }

            _writing = true;
            _modelNotified = false;
            try
            {
                Property.SetValue(Target, value);
                if (!_modelNotified)
                    FlowBloxComponentHelper.RaisePropertyChanged(Target, Property.Name);
            }
            finally
            {
                _writing = false;
            }
            Committed?.Invoke(this, EventArgs.Empty);
            // Cross-property validators must see the updated working copy. A semantic
            // error blocks Save, while allowing another field to repair the relationship.
            ValidateCurrentValue();
            // Preserve a text draft such as "1,20" while reflecting setter normalization to other editors.
            _value = Property.GetValue(Target);
            ObserveValue(_value);
            if (!fromText)
                _text = FormatValue(_value);
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or ArgumentException or ValidationException or TargetInvocationException)
        {
            _conversionError = true;
            SetError(exception.InnerException?.Message ?? exception.Message);
        }
        finally
        {
            Notify(nameof(Value));
            Notify(nameof(Text));
        }
    }

    private object ConvertValue(object input)
    {
        var type = Nullable.GetUnderlyingType(Property.PropertyType) ?? Property.PropertyType;
        if (input == null || input is string text && string.IsNullOrWhiteSpace(text) && type != typeof(string))
        {
            if (!Property.PropertyType.IsValueType || Nullable.GetUnderlyingType(Property.PropertyType) != null)
                return null;
            throw new FormatException();
        }
        if (type.IsInstanceOfType(input))
            return input;
        var source = input.ToString().Trim();
        if (type == typeof(float) || type == typeof(double))
            return Convert.ChangeType(source.Replace(',', '.'), type, CultureInfo.InvariantCulture);
        if (type == typeof(int) || type == typeof(long))
            return Convert.ChangeType(source, type, CultureInfo.InvariantCulture);
        if (type.IsEnum)
            return Enum.Parse(type, source);
        return TypeDescriptor.GetConverter(type).ConvertFrom(null, CultureInfo.CurrentCulture, input);
    }

    private static string FormatValue(object value) => value is IFormattable formattable
        ? formattable.ToString(null, CultureInfo.CurrentCulture)
        : value?.ToString() ?? string.Empty;

    private void ModelChanged(object sender, PropertyChangedEventArgs args)
    {
        if (_writing)
        {
            if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == Property.Name)
                _modelNotified = true;
            return;
        }
        _dispatch(() =>
        {
            if (_disposed)
                return;
            if (string.IsNullOrEmpty(args.PropertyName) || args.PropertyName == Property.Name)
                Refresh();
            else if (!_conversionError)
                ValidateCurrentValue();
            Notify(nameof(IsReadOnly));
            ModelRefreshed?.Invoke(this, EventArgs.Empty);
        });
    }

    private void Refresh()
    {
        _value = Property.GetValue(Target);
        ObserveValue(_value);
        _text = FormatValue(_value);
        _conversionError = false;
        ValidateCurrentValue();
        Notify(nameof(Value));
        Notify(nameof(Text));
    }

    private void ValidateCurrentValue()
    {
        var results = new List<ValidationResult>();
        var context = new ValidationContext(Target) { MemberName = Property.Name };
        Validator.TryValidateProperty(Property.GetValue(Target), context, results);
        SetError(results.Count == 0 ? null : string.Join(Environment.NewLine, results.Select(result => result.ErrorMessage)));
    }

    private void SetError(string error)
    {
        if (_error == error)
            return;
        _error = error;
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(Value)));
        ErrorsChanged?.Invoke(this, new DataErrorsChangedEventArgs(nameof(Text)));
        Notify(nameof(HasErrors));
    }

    private void Notify(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    private void ObserveValue(object value)
    {
        if (ReferenceEquals(value, _observedValue))
            return;
        if (_observedValue != null)
            _observedValue.PropertyChanged -= ReferencedValueChanged;
        if (_observedField != null)
            _observedField.OnNameChanged -= ReferencedFieldNameChanged;
        // Collections have their own change pipeline. Observing their Count notification
        // here would refresh the grid before its CollectionChanged event completes.
        _observedValue = value is IList ? null : value as INotifyPropertyChanged;
        _observedField = value as FieldElement;
        if (_observedValue != null)
            _observedValue.PropertyChanged += ReferencedValueChanged;
        if (_observedField != null)
            _observedField.OnNameChanged += ReferencedFieldNameChanged;
    }

    private void ReferencedFieldNameChanged(FieldElement field, string oldName, string newName) => RefreshReferencedText();
    private void ReferencedValueChanged(object sender, PropertyChangedEventArgs args) => RefreshReferencedText();

    private void RefreshReferencedText() => _dispatch(() =>
    {
        if (_disposed || _writing)
            return;
        _text = FormatValue(Property.GetValue(Target));
        Notify(nameof(Text));
        ModelRefreshed?.Invoke(this, EventArgs.Empty);
    });

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        ObserveValue(null);
        if (Target is INotifyPropertyChanged observable)
            observable.PropertyChanged -= ModelChanged;
        Committed = null;
        ModelRefreshed = null;
    }
}

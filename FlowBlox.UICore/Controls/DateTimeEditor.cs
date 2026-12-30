using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;

namespace FlowBlox.UICore.Avalonia.Controls;

/// <summary>
/// Combines native date and time pickers while retaining the complete nullable value.
/// </summary>
public sealed class DateTimeEditor : UserControl
{
    public static readonly StyledProperty<DateTime?> ValueProperty =
        AvaloniaProperty.Register<DateTimeEditor, DateTime?>(nameof(Value), defaultBindingMode: BindingMode.TwoWay);

    private readonly CalendarDatePicker _date = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TimePicker _time = new() { Margin = new Thickness(6, 0, 0, 0) };
    private bool _synchronizing;

    public DateTimeEditor()
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        grid.Children.Add(_date);
        Grid.SetColumn(_time, 1);
        grid.Children.Add(_time);
        Content = grid;
        _date.SelectedDateChanged += (_, _) => UpdateValue();
        _time.SelectedTimeChanged += (_, _) => UpdateValue();
        Synchronize();
    }

    public DateTime? Value
    {
        get => GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValueProperty)
            Synchronize();
    }

    private void Synchronize()
    {
        _synchronizing = true;
        try
        {
            _date.SelectedDate = Value?.Date;
            _time.SelectedTime = Value?.TimeOfDay;
            _time.IsEnabled = Value.HasValue;
        }
        finally
        {
            _synchronizing = false;
        }
    }

    private void UpdateValue()
    {
        if (_synchronizing)
            return;
        DateTime? result = _date.SelectedDate.HasValue
            ? DateTime.SpecifyKind(_date.SelectedDate.Value.Date + (_time.SelectedTime ?? TimeSpan.Zero), Value?.Kind ?? DateTimeKind.Unspecified)
            : null;
        SetCurrentValue(ValueProperty, result);
    }
}

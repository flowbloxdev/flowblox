using System;
using System.ComponentModel;

namespace FlowBlox.AvaloniaDesktop.Services;

public sealed class NotificationToggleOption : NotificationUiOption, INotifyPropertyChanged
{
    private readonly Func<bool, bool> _tryApplyValue;
    private bool _isChecked;

    public NotificationToggleOption(bool isChecked, Func<bool, bool> tryApplyValue)
    {
        _isChecked = isChecked;
        _tryApplyValue = tryApplyValue ?? throw new ArgumentNullException(nameof(tryApplyValue));
    }

    public bool IsChecked => _isChecked;

    public bool TrySetChecked(bool value)
    {
        if (_isChecked == value)
            return true;

        if (!_tryApplyValue(value))
            return false;

        _isChecked = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChecked)));
        return true;
    }

    public event PropertyChangedEventHandler PropertyChanged;

}

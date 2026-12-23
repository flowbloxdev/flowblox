using System.ComponentModel;
using FlowBlox.Core;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Resources;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.ViewModels;

public class NotificationOverrideItem : INotifyPropertyChanged
{
    private NotificationType _selectedNotificationType;

    public NotificationOverrideItem(Enum enumValue, NotificationType defaultType, NotificationType selectedType)
    {
        EnumValue = enumValue;
        DefaultNotificationType = defaultType;
        _selectedNotificationType = selectedType;
        var defaultIcon = new UIIconDefinition(typeof(FlowBloxIcons), nameof(FlowBloxIcons.cog_outline), "#708F9A", 16);
        NotificationTypeChoices = Enum.GetValues<NotificationType>()
            .Select(type => new SelectionDropDown.Item(
                type.GetDisplayName(),
                type,
                null,
                icon: type == defaultType ? defaultIcon : default,
                toolTip: type == defaultType ? string.Format(Text("State_Default"), DefaultNotificationTypeDisplayName) : null))
            .ToList();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public Type EnumType => EnumValue.GetType();
    public Enum EnumValue { get; }
    public string EnumDisplayName => EnumValue.GetDisplayName();
    public NotificationType DefaultNotificationType { get; }
    public string DefaultNotificationTypeDisplayName => DefaultNotificationType.GetDisplayName();
    public IReadOnlyList<SelectionDropDown.Item> NotificationTypeChoices { get; }
    public bool IsOverridden => SelectedNotificationType != DefaultNotificationType;
    public string StateToolTip => string.Format(
        Text(IsOverridden ? "State_Overridden" : "State_Default"),
        DefaultNotificationTypeDisplayName);
    public FlowBloxComboBoxStatus SelectionStatus => SelectionDropDown.CreateOverrideStatus(IsOverridden, StateToolTip);

    public NotificationType SelectedNotificationType
    {
        get => _selectedNotificationType;
        set
        {
            if (_selectedNotificationType == value)
                return;

            _selectedNotificationType = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedNotificationType)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsOverridden)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(StateToolTip)));
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectionStatus)));
        }
    }

    private static string Text(string key) =>
        FlowBloxResourceUtil.GetLocalizedString(key, typeof(ManageNotificationsWindow));
}

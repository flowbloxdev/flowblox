using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed class ComboBoxStatusFixture : INotifyPropertyChanged
{
    private NotificationType _selected = NotificationType.Warning;
    private NotificationType _standard = NotificationType.Warning;

    public event PropertyChangedEventHandler PropertyChanged;

    [Display(Name = "Notification type")]
    [FlowBloxComboBox(StatusMemberName = nameof(Status))]
    [FlowBloxUI(UISelectionButtons.None)]
    public NotificationType Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
        }
    }

    public NotificationType Standard
    {
        get => _standard;
        set
        {
            _standard = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Standard)));
        }
    }

    [DependsOnProperty(MemberName = nameof(Standard))]
    public FlowBloxComboBoxStatus Status =>
        SelectionDropDown.CreateOverrideStatus(Selected != Standard, $"Default: {Standard}");
}

using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.UICore.Shared.Commands;
using System.Collections.ObjectModel;
using System.Windows.Input;
using FlowBlox.Core.Attributes;

namespace FlowBlox.UICore.ViewModels
{
    public class NotificationOverrideItem
    {
        public Type EnumType { get; set; }
        public Enum EnumValue { get; set; }
        public string EnumDisplayName { get; set; }
        public NotificationType SelectedNotificationType { get; set; }
    }

    public class ManageNotificationOverridesViewModel
    {
        private readonly BaseFlowBlock _flowBlock;
        private readonly Action _close;
        private readonly Func<Task<bool>> _confirmReset;

        public ObservableCollection<NotificationOverrideItem> Items { get; }

        public ObservableCollection<NotificationType> NotificationTypes { get; }

        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand ResetCommand { get; }

        public ManageNotificationOverridesViewModel()
        {
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(Cancel);
            ResetCommand = new RelayCommand(Reset);

            Items = new ObservableCollection<NotificationOverrideItem>();
            NotificationTypes = new ObservableCollection<NotificationType>();
        }

        public ManageNotificationOverridesViewModel(BaseFlowBlock flowBlock, Action close, Func<Task<bool>> confirmReset) : this()
        {
            _flowBlock = flowBlock;
            _close = close;
            _confirmReset = confirmReset;

            LoadItems();
            LoadNotificationTypes();
        }

        private void LoadNotificationTypes()
        {
            this.NotificationTypes.AddRange(Enum.GetValues(typeof(NotificationType)).Cast<NotificationType>());
        }

        private void LoadItems()
        {
            foreach (var enumType in _flowBlock.NotificationTypes)
            {
                foreach (Enum enumValue in Enum.GetValues(enumType))
                {
                    var displayName = enumValue.GetDisplayName();
                    var currentType = _flowBlock.GetCurrentNotificationType(enumValue);

                    Items.Add(new NotificationOverrideItem
                    {
                        EnumType = enumType,
                        EnumValue = enumValue,
                        EnumDisplayName = displayName,
                        SelectedNotificationType = currentType
                    });
                }
            }
        }

        private void Save()
        {
            foreach (var item in Items)
            {
                _flowBlock.OverrideNotificationType(item.EnumValue, item.SelectedNotificationType);
            }

            _flowBlock.OnAfterSave();
            _close();
        }

        private void Cancel()
        {
            _close();
        }

        private async void Reset()
        {
            var confirmed = await _confirmReset();

            if (confirmed != true)
                return;

            _flowBlock.ResetNotificationOverrides();
            Items.Clear();
            LoadItems();
            _flowBlock.OnAfterSave();
        }
    }

    public class NotificationItem
    {
        public Type EnumType { get; set; }
        public Enum EnumValue { get; set; }
        public bool IsSuppressed { get; set; }
        public string EnumDisplayName { get; internal set; }
    }
}

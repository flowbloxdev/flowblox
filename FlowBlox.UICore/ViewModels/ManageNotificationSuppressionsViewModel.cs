using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.UICore.Commands;
using FlowBlox.UICore.Resources;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.Controls;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.ViewModels
{
    public class ManageNotificationOverridesViewModel
    {
        private readonly BaseFlowBlock _flowBlock;
        private readonly Window _ownerWindow;

        public ObservableCollection<NotificationOverrideItem> Items { get; }

        public ICommand SaveCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand ResetCommand { get; }

        public ManageNotificationOverridesViewModel()
        {
            SaveCommand = new RelayCommand(Save);
            CancelCommand = new RelayCommand(Cancel);
            ResetCommand = new RelayCommand(Reset);

            Items = new ObservableCollection<NotificationOverrideItem>();
        }

        public ManageNotificationOverridesViewModel(BaseFlowBlock flowBlock, Window ownerWindow) : this()
        {
            _flowBlock = flowBlock;
            _ownerWindow = ownerWindow;

            LoadItems();
        }

        private void LoadItems()
        {
            foreach (var enumType in _flowBlock.NotificationTypes)
            {
                foreach (Enum enumValue in Enum.GetValues(enumType))
                {
                    var currentType = _flowBlock.GetCurrentNotificationType(enumValue);
                    var defaultType = _flowBlock.GetDefaultNotificationType(enumValue);
                    Items.Add(new NotificationOverrideItem(enumValue, defaultType, currentType));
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
            _ownerWindow.Close();
        }

        private void Cancel()
        {
            _ownerWindow.Close();
        }

        private async void Reset()
        {
            var confirmed = await MessageBoxHelper.ShowQuestionAsync(
                _ownerWindow as MetroWindow,
                FlowBloxResourceUtil.GetLocalizedString("ResetConfirmation_Message", typeof(ManageNotificationsWindow)));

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

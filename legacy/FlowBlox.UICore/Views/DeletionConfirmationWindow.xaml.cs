using FlowBlox.Enums;
using FlowBlox.Core;
using FlowBlox.Core.Models.Deletion;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.Core.Util.Resources;
using MahApps.Metro.Controls;
using MahApps.Metro.IconPacks;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace FlowBlox.UICore.Views
{
    public partial class DeletionConfirmationWindow : MetroWindow
    {
        public DeletionConfirmationWindow(DeletionReport report)
        {
            InitializeComponent();
            DataContext = new ViewModels.DeletionConfirmation.ConfirmationViewModel(report);
        }

        private void Delete_Click(object sender, RoutedEventArgs e) => DialogResult = true;

        private void RootCards_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var list = (ListBox)sender;
            var item = ItemsControl.ContainerFromElement(list, e.OriginalSource as DependencyObject) as ListBoxItem;
            if (item != null && item.IsSelected && Keyboard.Modifiers == ModifierKeys.None)
            {
                list.Focus();
                list.SelectedItem = null;
                e.Handled = true;
            }
        }

        private void RootCards_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            var list = (ListBox)sender;
            if (e.Key == Key.Escape && list.SelectedItem != null)
            {
                list.SelectedItem = null;
                e.Handled = true;
            }
        }

    }
}

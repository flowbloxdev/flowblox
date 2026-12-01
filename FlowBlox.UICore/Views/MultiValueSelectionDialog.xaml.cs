using System.Windows;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Views
{
    /// <summary>
    /// Interaktionslogik für MultiValueSelectionDialog.xaml
    /// </summary>
    public partial class MultiValueSelectionDialog : MahApps.Metro.Controls.MetroWindow
    {
        private MultiValueSelectionDialogViewModel _viewModel;

        public MultiValueSelectionDialog(string title, string description, GenericSelectionHandler genericSelectionHandler)
        {
            InitializeComponent();
            _viewModel = new MultiValueSelectionDialogViewModel(title, description, genericSelectionHandler);
            ValueSelector.ItemsSource = genericSelectionHandler.Items
                .Select(item => new SelectionDropDown.Item(item.DisplayName, item, null))
                .ToList();
            DataContext = _viewModel;
        }

        public DisplayItem SelectedItem => _viewModel.SelectedItem;

        private void OkButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = true;
            Close();
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}

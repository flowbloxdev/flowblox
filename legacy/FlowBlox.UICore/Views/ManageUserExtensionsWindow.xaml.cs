using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.UICore.ViewModels;
using MahApps.Metro.Controls;
using System.Windows;

namespace FlowBlox.UICore.Views
{
    /// <summary>
    /// Interaktionslogik für ManageUserExtensionsWindow.xaml
    /// </summary>
    public partial class ManageUserExtensionsWindow : MetroWindow
    {
        public ManageUserExtensionsWindow(string userToken, FbUserData userData)
        {
            InitializeComponent();
            this.DataContext = new ManageUserExtensionsViewModel(
                SelectArchiveAsync,
                SaveArchiveAsync,
                userToken, userData);
        }

        private Task<string> SelectArchiveAsync()
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP files (*.zip)|*.zip" };
            return Task.FromResult(picker.ShowDialog(this) == true ? picker.FileName : null);
        }

        private Task<bool> SaveArchiveAsync(string name, byte[] bytes)
        {
            var picker = new Microsoft.Win32.SaveFileDialog { FileName = name, Filter = "ZIP files (*.zip)|*.zip" };
            if (picker.ShowDialog(this) != true)
                return Task.FromResult(false);
            System.IO.File.WriteAllBytes(picker.FileName, bytes);
            return Task.FromResult(true);
        }

        public void TreeView_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
        {
            var viewModel = (ManageUserExtensionsViewModel)this.DataContext;
            if (e.NewValue is FbExtensionResult extension)
            {
                viewModel.SelectedItem = extension;
            }
            else if (e.NewValue is FbVersionResult version)
            {
                viewModel.SelectedItem = version;
            }
            else
            {
                viewModel.SelectedItem = null;
            }
        }
    }
}

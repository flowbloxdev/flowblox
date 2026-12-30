using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Project;
using FlowBlox.UICore.ViewModels.ComponentLibrary;
using FlowBlox.UICore.Views;
using NativeLibraryView = FlowBlox.UICore.Avalonia.Views.ComponentLibraryViewControl;
using System;


namespace FlowBlox.AppWindow.Contents
{
    public class ComponentLibraryView : NativePanel
    {
        private readonly NativeLibraryView _componentLibraryViewControl;
        private readonly ComponentLibraryViewModel _viewModel;

        public ComponentLibraryView()
        {
            Text = FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Title", typeof(FlowBlox.UICore.Shared.Resources.ComponentLibraryTexts));
            Name = nameof(ComponentLibraryView);

            _componentLibraryViewControl = new NativeLibraryView(Dispatch);
            _viewModel = _componentLibraryViewControl.ViewModel;
            if (_viewModel != null)
                _viewModel.ManageExtensionsRequested += ViewModel_ManageExtensionsRequested;

            Content = _componentLibraryViewControl;


        }

        internal void UpdateUI()
        {
        }

        private async void ViewModel_ManageExtensionsRequested(object sender, EventArgs e) =>
            await AppWindow.Instance.ShowExtensionsAsync();

        protected override void Dispose(bool disposing)
        {
            if (disposing && _viewModel != null)
            {
                _viewModel.ManageExtensionsRequested -= ViewModel_ManageExtensionsRequested;
            }

            base.Dispose(disposing);
        }
    }
}

using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Shared.Interfaces;


namespace FlowBlox.AppWindow.Contents
{
    public class ManagedObjectsView : NativePanel
    {
        private readonly ManagedObjectsViewControl _managedObjectsViewControl;

        public ManagedObjectsView()
        {
            Text = FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Title", typeof(FlowBlox.UICore.Shared.Resources.ManagedObjectsTexts));
            Name = nameof(ManagedObjectsView);

            _managedObjectsViewControl = new ManagedObjectsViewControl(
                FlowBloxServiceLocator.Instance.GetService<IManagedObjectDialogs>(), Dispatch);
            Content = _managedObjectsViewControl;


        }

        internal void AfterProjectFullyInitialized()
        {
            _managedObjectsViewControl.ViewModel.AfterProjectFullyInitialized();
        }

        internal void UpdateUI()
        {
        }
    }
}

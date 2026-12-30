using FlowBlox.UICore.Avalonia.Views;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Shared.Interfaces;


namespace FlowBlox.AppWindow.Contents
{
    public class TestView : NativePanel
    {
        private readonly TestViewControl _testViewControl;

        public TestView()
        {
            Text = FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString("Title", typeof(FlowBlox.UICore.Shared.Resources.TestTexts));
            Name = nameof(TestView);

            _testViewControl = new TestViewControl(
                FlowBlox.UICore.Shared.Utilities.DesktopFileEditor.OpenUsingEditor,
                FlowBloxServiceLocator.Instance.GetService<ITestDefinitionDialogs>(), Dispatch);
            Content = _testViewControl;


        }

        internal void AfterProjectFullyInitialized()
        {
            _testViewControl.ViewModel.AfterProjectFullyInitialized();
        }

        internal void UpdateUI()
        {
        }
    }
}

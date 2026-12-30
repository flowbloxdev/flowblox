using FlowBlox.AvaloniaDesktop.Resources;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Avalonia.Views;


namespace FlowBlox.AppWindow.Contents
{
    public class ProblemsView : NativePanel
    {
        private readonly ProblemsViewControl _problemsViewControl;

        public ProblemsView()
        {
            Text = FlowBloxResourceUtil.GetLocalizedString("ProblemsView_Text", typeof(FlowBloxMainUITexts));
            Name = Text;

            _problemsViewControl = new ProblemsViewControl();
            Content = _problemsViewControl;


        }

        internal void Append(ProblemTrace problemTrace)
        {
            Dispatch(() => _problemsViewControl.Append(problemTrace));
        }
    }
}

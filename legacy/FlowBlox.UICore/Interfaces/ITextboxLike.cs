using System.Windows.Input;

namespace FlowBlox.UICore.Interfaces
{
    public interface ITextBoxLike : Shared.Interfaces.IPropertyTextEditor
    {
        void AddClickHandler(MouseButtonEventHandler handler);
    }
}

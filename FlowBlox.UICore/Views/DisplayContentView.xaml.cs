using FlowBlox.UICore.ViewModels;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.Views
{
    public partial class DisplayContentView : MetroWindow
    {
        public DisplayContentView(string contentText, string? title = null)
        {
            InitializeComponent();
            if (!string.IsNullOrWhiteSpace(title))
                Title = title;

            DataContext = new DisplayContentViewModel(this, contentText);
        }
    }
}

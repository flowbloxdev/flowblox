using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.ViewModels;
using Texts = FlowBlox.UICore.Resources.ExampleProjectsWindow;
using MahApps.Metro.Controls;
using System.Windows.Input;

namespace FlowBlox.UICore.Views
{
    public partial class ExampleProjectsWindow : MetroWindow
    {
        public ExampleProjectsWindow() : this(selectSkill: false)
        {
        }

        public ExampleProjectsWindow(bool selectSkill)
        {
            InitializeComponent();
            DataContext = new ExampleProjectsViewModel(this, selectSkill);
            if (!selectSkill)
                return;

            Title = FlowBloxResourceUtil.GetLocalizedString(nameof(Texts.Skill_Title), typeof(Texts));
            HeaderTitle.Text = Title;
            HeaderDescription.Text = FlowBloxResourceUtil.GetLocalizedString(nameof(Texts.Skill_Description), typeof(Texts));
            OpenLabel.Text = FlowBloxResourceUtil.GetLocalizedString(nameof(Texts.Skill_Select), typeof(Texts));
            OpenIcon.Kind = MahApps.Metro.IconPacks.PackIconMaterialKind.Check;
        }

        private void ProjectsList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (DataContext is ExampleProjectsViewModel viewModel && viewModel.OpenCommand.CanExecute(null))
                viewModel.OpenCommand.Execute(null);
        }
    }
}

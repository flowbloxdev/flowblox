using System.Windows;
using System.Windows.Controls;

namespace FlowBlox.UICore.Views.ProjectPanel
{
    public partial class IterationProgressBadge : UserControl
    {
        public static readonly DependencyProperty IsInputProperty =
            DependencyProperty.Register(nameof(IsInput), typeof(bool), typeof(IterationProgressBadge));

        public static readonly DependencyProperty HasProgressProperty =
            DependencyProperty.Register(nameof(HasProgress), typeof(bool), typeof(IterationProgressBadge));

        public static readonly DependencyProperty IsCompletedProperty =
            DependencyProperty.Register(nameof(IsCompleted), typeof(bool), typeof(IterationProgressBadge));

        public static readonly DependencyProperty ProgressTextProperty =
            DependencyProperty.Register(nameof(ProgressText), typeof(string), typeof(IterationProgressBadge));

        public bool IsInput
        {
            get => (bool)GetValue(IsInputProperty);
            set => SetValue(IsInputProperty, value);
        }

        public bool HasProgress
        {
            get => (bool)GetValue(HasProgressProperty);
            set => SetValue(HasProgressProperty, value);
        }

        public bool IsCompleted
        {
            get => (bool)GetValue(IsCompletedProperty);
            set => SetValue(IsCompletedProperty, value);
        }

        public string ProgressText
        {
            get => (string)GetValue(ProgressTextProperty);
            set => SetValue(ProgressTextProperty, value);
        }

        public IterationProgressBadge()
        {
            InitializeComponent();
        }
    }
}

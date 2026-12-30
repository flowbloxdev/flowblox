using Avalonia.Controls;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class PasswordResetWindow : Window
{
    public PasswordResetWindow(string apiUrl)
    {
        InitializeComponent();
        ViewModel = new PasswordResetViewModel(result => Close(result), apiUrl);
        DataContext = ViewModel;
    }

    public PasswordResetViewModel ViewModel { get; }
}

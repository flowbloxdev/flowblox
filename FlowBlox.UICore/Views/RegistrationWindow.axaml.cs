using Avalonia.Controls;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class RegistrationWindow : Window
{
    public RegistrationWindow(string apiUrl)
    {
        InitializeComponent();
        ViewModel = new RegistrationViewModel(result => Close(result), apiUrl);
        DataContext = ViewModel;
    }

    public RegistrationViewModel ViewModel { get; }
}

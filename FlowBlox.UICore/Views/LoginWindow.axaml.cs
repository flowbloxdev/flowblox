using Avalonia.Controls;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class LoginWindow : Window
{
    public LoginWindow(string? apiUrl = null)
    {
        InitializeComponent();
        ViewModel = new LoginWindowViewModel((result, payload) =>
        {
            Tag = payload;
            Close(result);
        }, ShowPasswordResetAsync, apiUrl);
        DataContext = ViewModel;
    }

    public LoginWindowViewModel ViewModel { get; }

    private Task ShowPasswordResetAsync(string apiUrl)
    {
        var dialog = new PasswordResetWindow(apiUrl)
        {
            Icon = Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return dialog.ShowDialog<bool>(this);
    }
}

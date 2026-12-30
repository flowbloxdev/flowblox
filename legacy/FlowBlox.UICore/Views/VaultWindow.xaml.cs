using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using FlowBlox.UICore.ViewModels;
using MahApps.Metro.Controls;

namespace FlowBlox.UICore.Views;

public partial class VaultWindow : MetroWindow
{
    private bool _updatingPassword;
    private bool _closeConfirmed;
    private bool _closeConfirmationOpen;

    public VaultWindow()
    {
        InitializeComponent();
        ViewModel = new VaultViewModel();
        DataContext = ViewModel;
        ViewModel.PropertyChanged += SelectionChanged;
        UpdateValueEditor();
    }

    public VaultViewModel ViewModel { get; }

    private void SelectionChanged(object sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(VaultViewModel.SelectedEntry))
        {
            foreach (var item in ViewModel.Entries)
                item.PropertyChanged -= EntryChanged;
            if (ViewModel.SelectedEntry != null)
                ViewModel.SelectedEntry.PropertyChanged += EntryChanged;
            UpdateValueEditor();
        }
    }

    private void EntryChanged(object sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(VaultItem.IsPassword))
            UpdateValueEditor();
    }

    private void Entries_SelectionChanged(object sender, SelectionChangedEventArgs args) => UpdateValueEditor();

    private void UpdateValueEditor()
    {
        if (ValueEditor == null || PasswordEditor == null || ViewModel == null)
            return;

        var protectedValue = ViewModel.SelectedEntry?.IsPassword == true;
        ValueEditor.Visibility = protectedValue ? Visibility.Collapsed : Visibility.Visible;
        PasswordEditor.Visibility = protectedValue ? Visibility.Visible : Visibility.Collapsed;
        _updatingPassword = true;
        try
        {
            PasswordEditor.Password = ViewModel.SelectedEntry?.Value ?? string.Empty;
        }
        finally
        {
            _updatingPassword = false;
        }
    }

    private void Password_Changed(object sender, RoutedEventArgs args)
    {
        if (!_updatingPassword && ViewModel.SelectedEntry?.IsPassword == true)
            ViewModel.SelectedEntry.Value = PasswordEditor.Password;
    }

    private void Add_Click(object sender, RoutedEventArgs args) => ViewModel.Add();
    private void Delete_Click(object sender, RoutedEventArgs args) => ViewModel.Delete();
    private async void Apply_Click(object sender, RoutedEventArgs args) => await ViewModel.ApplyAsync();
    private void Back_Click(object sender, RoutedEventArgs args) => Close();

    protected override async void OnClosing(CancelEventArgs args)
    {
        if (_closeConfirmed || !ViewModel.IsDirty)
        {
            base.OnClosing(args);
            return;
        }

        args.Cancel = true;
        base.OnClosing(args);
        if (_closeConfirmationOpen)
            return;

        _closeConfirmationOpen = true;
        try
        {
            if (await ViewModel.CanCloseAsync())
            {
                _closeConfirmed = true;
                Close();
            }
        }
        finally
        {
            _closeConfirmationOpen = false;
        }
    }

    protected override void OnClosed(EventArgs args)
    {
        ViewModel.PropertyChanged -= SelectionChanged;
        foreach (var item in ViewModel.Entries)
            item.PropertyChanged -= EntryChanged;
        base.OnClosed(args);
    }
}

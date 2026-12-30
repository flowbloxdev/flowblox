using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Interactivity;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class VaultWindow : Window
{
    private bool _closeConfirmed;
    private bool _closeConfirmationOpen;

    public VaultWindow(VaultViewModel? viewModel = null)
    {
        InitializeComponent();
        ViewModel = viewModel ?? new VaultViewModel();
        DataContext = ViewModel;
        ViewModel.PropertyChanged += SelectionChanged;
    }

    public VaultViewModel ViewModel { get; }

    private void SelectionChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(VaultViewModel.SelectedEntry))
            return;

        foreach (var item in ViewModel.Entries)
            item.PropertyChanged -= EntryChanged;
        if (ViewModel.SelectedEntry != null)
            ViewModel.SelectedEntry.PropertyChanged += EntryChanged;
        UpdateMask();
    }

    private void EntryChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(VaultItem.IsPassword))
            UpdateMask();
    }

    private void UpdateMask() => ValueEditor.PasswordChar = ViewModel.SelectedEntry?.IsPassword == true ? '\u25cf' : '\0';
    private void Add_Click(object? sender, RoutedEventArgs args) => ViewModel.Add();
    private void Delete_Click(object? sender, RoutedEventArgs args) => ViewModel.Delete();
    private async void Apply_Click(object? sender, RoutedEventArgs args) => await ViewModel.ApplyAsync();
    private void Back_Click(object? sender, RoutedEventArgs args) => Close();

    protected override async void OnClosing(WindowClosingEventArgs args)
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

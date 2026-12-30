using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class TransactionMonitorWindow : Window
{
    public TransactionMonitorWindow()
    {
        InitializeComponent();
        ViewModel = new TransactionMonitorViewModel(DispatchRefresh);
        DataContext = ViewModel;
        TransactionsGrid.ContextMenu!.DataContext = ViewModel;
        Closed += (_, _) => ViewModel.Dispose();
    }

    public TransactionMonitorViewModel ViewModel { get; }

    private static void DispatchRefresh(Action refresh)
    {
        if (Dispatcher.UIThread.CheckAccess())
            refresh();
        else
            Dispatcher.UIThread.Post(refresh);
    }

    private void Grid_LoadingRow(object? sender, DataGridRowEventArgs args)
    {
        var entry = args.Row.DataContext as TransactionMonitorEntryViewModel;
        args.Row.Classes.Set("current", entry?.IsCurrent == true);
    }

    private void Back_Click(object? sender, RoutedEventArgs args) => Close();

    private void Window_KeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key != Key.Escape)
            return;
        args.Handled = true;
        Close();
    }
}

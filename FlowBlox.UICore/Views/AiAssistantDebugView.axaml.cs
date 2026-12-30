using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// One data-driven card surface replaces the WPF message/usage/filter presentation variants.
/// </summary>
public partial class AiAssistantDebugView : Window
{
    private bool _synchronizing;

    public AiAssistantDebugView(AiAssistantChatViewModel runtime)
    {
        InitializeComponent();
        ViewModel = new AiAssistantDebugViewModel(runtime.DiagnosticService, runtime,
            new ViewModels.InnerContentViewModel(() => this), action => Dispatcher.UIThread.Post(action));
        DataContext = ViewModel;
        KindFilter.Flyout = CreateFilter(ViewModel.SystemMessageFilters.Kinds);
        OriginFilter.Flyout = CreateFilter(ViewModel.SystemMessageFilters.Origins);
        ViewModel.PropertyChanged += ModelChanged;
        SynchronizeSelection();
    }

    public AiAssistantDebugViewModel ViewModel { get; }

    private static MenuFlyout CreateFilter(IEnumerable<AiAssistantDebugFilterOption> options)
    {
        var menu = new MenuFlyout();
        foreach (var option in options)
        {
            var item = new MenuItem
            {
                Header = option.Label,
                ToggleType = MenuItemToggleType.CheckBox,
                StaysOpenOnClick = true
            };
            item.Bind(MenuItem.IsCheckedProperty, new Binding(nameof(option.IsSelected))
            {
                Source = option,
                Mode = BindingMode.TwoWay
            });
            menu.Items.Add(item);
        }
        return menu;
    }

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(ViewModel.SelectedCards))
            SynchronizeSelection();
    }

    private void SynchronizeSelection()
    {
        if (CardList.SelectedItems!.Count == ViewModel.SelectedCards.Count &&
            ViewModel.SelectedCards.All(card => CardList.SelectedItems.Contains(card)))
            return;

        _synchronizing = true;
        try
        {
            CardList.SelectedItems.Clear();
            foreach (var card in ViewModel.SelectedCards)
                CardList.SelectedItems.Add(card);
        }
        finally
        {
            _synchronizing = false;
        }
    }

    private void Cards_SelectionChanged(object? sender, SelectionChangedEventArgs args)
    {
        if (!_synchronizing && ViewModel != null)
            ViewModel.SetSelectedCards(CardList.SelectedItems!.Cast<AiAssistantDebugCard>().ToArray());
    }

    private void Back_Click(object? sender, RoutedEventArgs e) => Close();

    protected override void OnClosed(EventArgs e)
    {
        ViewModel.PropertyChanged -= ModelChanged;
        ViewModel.Dispose();
        base.OnClosed(e);
    }
}

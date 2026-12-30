using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.Toolbox;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ToolboxWindow : Window
{
    public ToolboxWindow(bool isSelectionMode = false, string? category = null)
    {
        InitializeComponent();
        ViewModel = new ToolboxWindowViewModel(isSelectionMode, category);
        DataContext = ViewModel;
        Category.ItemTemplate = new FuncDataTemplate<FlowBloxToolboxCategoryItem>((item, _) => new TextBlock { Text = item?.DisplayName });
        Category.SelectionChanged += (_, _) =>
        {
            if (ViewModel.SelectedToolboxElement != null && Category.SelectedItem is FlowBloxToolboxCategoryItem selected)
                ViewModel.SelectedToolboxElement.ToolboxCategory = selected.Name;
        };
        ElementName.TextChanged += (_, _) => RefreshActions();
        ElementContent.TextChanged += (_, _) => RefreshActions();
        ViewModel.PropertyChanged += ModelChanged;
        ViewModel.RequestClose += RequestClose;
        BackButton.Click += (_, _) => Close(false);
        SelectButton.Click += (_, _) => Select();
        Elements.DoubleTapped += (_, _) => Select();
        ApplyButton.Click += async (_, _) =>
        {
            if (!ViewModel.CanSave)
                return;
            ViewModel.SaveCommand.Execute(null);
            await FlowBloxServiceLocator.Instance.GetService<UICore.Interfaces.IFlowBloxMessageBoxService>()
                .ShowMessageBoxAsync(ToolboxTexts.Get("Message_SaveSuccessful"), Title, FlowBloxMessageBoxTypes.Information);
        };
        RefreshActions();
    }

    public ToolboxWindowViewModel ViewModel { get; }
    public ToolboxElement? SelectedToolboxElement => ViewModel.SelectedToolboxElement;

    private void Select()
    {
        if (ViewModel.CanSelect)
            Close(true);
    }

    private void RequestClose(object? sender, EventArgs args) => Close(true);

    private void ModelChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(ViewModel.SelectedToolboxElement))
            return;
        Category.SelectedItem = ViewModel.ToolboxTypes.FirstOrDefault(category => category.Name == SelectedToolboxElement?.ToolboxCategory);
        ElementName.IsReadOnly = ElementContent.IsReadOnly = SelectedToolboxElement?.IsEditable != true;
        Category.IsEnabled = SelectedToolboxElement?.IsEditable == true;
        RefreshActions();
    }

    private void RefreshActions()
    {
        if (ViewModel == null)
            return;
        ApplyButton.IsEnabled = ViewModel.CanSave;
        SelectButton.IsEnabled = ViewModel.CanSelect;
        foreach (var command in new[] { ViewModel.SaveCommand, ViewModel.SelectCommand, ViewModel.RemoveCommand })
            (command as UICore.Shared.Commands.RelayCommand)?.Invalidate();
    }

    protected override void OnClosed(EventArgs args)
    {
        ViewModel.PropertyChanged -= ModelChanged;
        ViewModel.RequestClose -= RequestClose;
        base.OnClosed(args);
    }
}

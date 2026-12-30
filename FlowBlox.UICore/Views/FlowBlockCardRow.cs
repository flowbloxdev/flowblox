using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Input;
using Avalonia.Media;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBlox.UICore.Avalonia.Views;

public sealed class FlowBlockCardRow : Border
{
    private static readonly FuncValueConverter<bool, IBrush> SelectionBrush = new(selected =>
        selected ? Brush.Parse("#2F5268") : Brushes.Transparent);
    public FlowBlockRenderRowViewModel Row { get; }

    public FlowBlockCardRow(FlowBlockRenderRowViewModel row, ProjectPanelViewModel graph)
    {
        Row = row;
        DataContext = row;
        Height = 24;
        Background = Brushes.Transparent;
        ToolTip.SetTip(this, row.EffectiveTooltip);
        this.Bind(BackgroundProperty, new Binding(nameof(FlowBlockRenderRowViewModel.IsSelected)) { Source = row, Converter = SelectionBrush });
        var image = new Image
        {
            Width = 13,
            Height = 13
        };
        AttachedToVisualTree += (_, _) => image.Source = this.FindResource("ProjectPanel.Image." + row.Kind) as IImage
            ?? this.FindResource("ProjectPanel.Image.property") as IImage;
        var grid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("34,110,*")
        };
        grid.Children.Add(image);
        var label = new TextBlock
        {
            Text = row.Label,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);
        var value = new TextBlock
        {
            Text = row.Value,
            VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        Grid.SetColumn(value, 2);
        grid.Children.Add(value);
        Child = grid;
        ContextMenu = new ContextMenu
        {
            ItemsSource = new[]
            {
                new MenuItem
                {
                    Header = ProjectPanelTexts.Get("ContextMenu_CopyValue"),
                    Command = graph.CopyRowValueCommand,
                    CommandParameter = row,
                    IsVisible = row.CanCopyValue
                }
            }
        };
        PointerPressed += (_, e) =>
        {
            graph.SelectRow(row);
            if (e.ClickCount == 2 && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            {
                graph.OpenRowTarget(row);
                e.Handled = true;
            }
        };
    }
}

using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using FlowBlox.Core.Models.Deletion;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.ViewModels.DeletionConfirmation;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class DeletionConfirmationWindow : Window
{
    public DeletionConfirmationWindow(DeletionReport report)
    {
        InitializeComponent();
        DataContext = ViewModel = new ConfirmationViewModel(report);
        var style = new Style(selector => selector.OfType<ContentControl>().Class("deletion-icon"));
        style.Setters.Add(new Setter(ContentControl.ContentTemplateProperty,
            new FuncDataTemplate<ConfirmationCard>((card, _) => new PathIcon
            {
                Width = 18,
                Height = 18,
                Data = SvgIconGeometry.Parse(card?.Icon == "InformationOutline" ? FlowBlox.Core.FlowBloxIcons.information_outline : FlowBlox.Core.FlowBloxIcons.alert_outline),
                Foreground = Brush.Parse(card?.Accent ?? "#3A6EA5")
            })));
        Styles.Add(style);
        BackButton.Click += (_, _) => Close(false);
        DeleteButton.Click += (_, _) => Close(true);
        RootCards.KeyDown += (_, args) =>
        {
            if (args.Key == Key.Escape && RootCards.SelectedItem != null)
            {
                RootCards.SelectedItem = null;
                args.Handled = true;
            }
        };
        RootCards.AddHandler(PointerPressedEvent, (_, args) =>
        {
            var item = (args.Source as Control)?.GetSelfAndVisualAncestors().OfType<ListBoxItem>().FirstOrDefault();
            if (item?.IsSelected == true && args.KeyModifiers == KeyModifiers.None)
            {
                RootCards.SelectedItem = null;
                args.Handled = true;
            }
        }, global::Avalonia.Interactivity.RoutingStrategies.Tunnel);
    }

    public ConfirmationViewModel ViewModel { get; }
}

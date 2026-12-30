using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using FlowBlox.Core;
using FlowBlox.Core.Attributes;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class PropertyWindow
{
    private const string ContinueMarker = "$$CONTINUE$$";

    private void LoadExplanations(object target)
    {
        Explanations.Header = PropertyWindowTexts.Get("AdditionalInformation");
        foreach (var explanation in target.GetType().GetCustomAttributes(typeof(FlowBloxSpecialExplanationAttribute), true)
                     .Cast<FlowBloxSpecialExplanationAttribute>())
        {
            var text = explanation.GetResolvedSpecialExplanation();
            if (string.IsNullOrWhiteSpace(text))
                continue;

            var row = new DockPanel();
            var icon = new Image
            {
                Width = 16,
                Height = 16,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Top,
                Source = new DrawingImage(new GeometryDrawing
                {
                    Geometry = SvgIconGeometry.Parse(FlowBloxIcons.information_outline),
                    Brush = Color.TryParse(explanation.Color, out var color)
                        ? new SolidColorBrush(color)
                        : Brushes.SteelBlue
                })
            };
            DockPanel.SetDock(icon, Dock.Left);
            row.Children.Add(icon);

            var content = new StackPanel { Spacing = 4 };
            var markerIndex = text.IndexOf(ContinueMarker, StringComparison.Ordinal);
            content.Children.Add(new Markdown.Avalonia.MarkdownScrollViewer
            {
                Markdown = markerIndex < 0 ? text : text[..markerIndex].TrimEnd(),
                MaxHeight = 220
            });
            if (markerIndex >= 0)
            {
                var readMore = new Button
                {
                    Name = "ReadMoreButton",
                    Classes = { "dialog-action" },
                    Content = PropertyWindowTexts.Get("ReadMore"),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                var fullText = text.Replace(ContinueMarker, string.Empty, StringComparison.Ordinal).Trim();
                readMore.Click += async (_, _) => await ShowFullExplanationAsync(fullText);
                content.Children.Add(readMore);
            }
            row.Children.Add(content);
            ExplanationItems.Children.Add(row);
        }
        Explanations.IsVisible = ExplanationItems.Children.Count > 0;
    }

    private Task<bool> ShowFullExplanationAsync(string text)
    {
        var dialog = new DisplayContentView(text)
        {
            Icon = Icon,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };
        return dialog.ShowDialog<bool>(this);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Linq;
using FlowBlox.Core;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Automation;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using AvaloniaGrid = global::Avalonia.Controls.Grid;

namespace FlowBlox.AvaloniaDesktop.Dialogs;

internal sealed partial class MessageBoxWindow : Window
{
    // Only closed, standalone info/warning containers are interpreted. Other text remains literal.
    private static readonly Regex MessageContainerPattern = new(
        @"^:::(?:box (?<kind>info|warning)(?: (?<icon>bulb|alert))?|text (?<tone>neutral|warning|error))[^\S\r\n]*\r?\n(?<text>[\s\S]*?)\r?\n:::[^\S\r\n]*(?=\r?$)",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);
    private static readonly Geometry BulbGeometry = SvgIconGeometry.Parse(FlowBloxIcons.lightbulb_outline);
    private static readonly Geometry AlertGeometry = SvgIconGeometry.Parse(FlowBloxIcons.alert_circle_outline);
    private static readonly Geometry WarningGeometry = SvgIconGeometry.Parse(FlowBloxIcons.alert_outline);
    private static readonly IBrush WarningBrush = Brush.Parse("#FFB547");
    private static readonly IBrush WarningForeground = Brush.Parse("#FFE0A6");
    private static readonly IBrush InfoForeground = Brush.Parse("#D7D7DA");
    private static readonly IBrush BulbBrush = Brush.Parse("#E6C86E");
    private static readonly IBrush AlertBrush = Brush.Parse("#E6BD65");
    private static readonly IBrush LinkBrush = Brush.Parse("#82C5FF");
    private static readonly IBrush HoverLinkBrush = Brush.Parse("#B7DFFF");

    public MessageBoxWindow(
        string message,
        string title,
        MessageBoxButtons buttons,
        MessageBoxIcon icon,
        string yesButtonText = null,
        string noButtonText = null,
        MessageBoxResult defaultResult = MessageBoxResult.No,
        IReadOnlyList<MessageBoxChoice> choices = null,
        IReadOnlyList<MessageBoxItem> items = null)
    {
        AvaloniaXamlLoader.Load(this);
        Title = title;
        this.FindControl<TextBlock>("Caption").Text = title;
        var messageText = (message ?? string.Empty).ReplaceLineEndings("\n");
        var displayText = SetMessage(messageText);
        if (items != null && items.Count > 0)
            AddItems(items);
        // Include the icon column, horizontal margins and border in the window width.
        var measured = new FormattedText(displayText, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface(FontFamily), 13, Brushes.White);
        var measuredTitle = new FormattedText(title ?? string.Empty, CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight, new Typeface(FontFamily), 23, Brushes.White);
        const double horizontalChrome = 64 + 48 + 2;
        Width = Math.Clamp(
            Math.Max(measured.WidthIncludingTrailingWhitespace, measuredTitle.WidthIncludingTrailingWhitespace) + horizontalChrome
                + (MessageContainerPattern.IsMatch(messageText) ? 24 : 0),
            MinWidth,
            MaxWidth);
        if (choices != null)
            Width = MaxWidth;
        var german = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de";
        var affirmative = this.FindControl<Button>("Affirmative");
        var negative = this.FindControl<Button>("Negative");
        affirmative.Content = buttons == MessageBoxButtons.YesNo ? yesButtonText ?? (german ? "Ja" : "Yes") : "OK";
        negative.Content = noButtonText ?? (german ? "Nein" : "No");
        negative.IsVisible = buttons == MessageBoxButtons.YesNo;
        affirmative.IsDefault = buttons == MessageBoxButtons.Ok || defaultResult == MessageBoxResult.Yes;
        negative.IsDefault = buttons == MessageBoxButtons.YesNo && defaultResult == MessageBoxResult.No;
        affirmative.Click += (_, _) => Close(buttons == MessageBoxButtons.YesNo ? MessageBoxResult.Yes : MessageBoxResult.Ok);
        negative.Click += (_, _) => Close(MessageBoxResult.No);
        var (symbol, color) = icon switch
        {
            MessageBoxIcon.Error => ("!", "#D44D5C"),
            MessageBoxIcon.Warning => ("!", "#BA8B2B"),
            MessageBoxIcon.Question => ("?", "#4775C8"),
            _ => ("i", "#4775C8")
        };
        this.FindControl<TextBlock>("Symbol").Text = symbol;
        this.FindControl<Border>("SymbolBackground").Background = Brush.Parse(color);
        Button defaultButton = negative.IsDefault ? negative : affirmative;
        var actions = this.FindControl<WrapPanel>("Actions");
        if (choices != null)
        {
            var actionBorderBrush = negative.BorderBrush;
            actions.Children.Clear();
            foreach (var choice in choices)
            {
                var button = new Button
                {
                    Content = CreateChoiceContent(choice),
                    Tag = choice.Id,
                    IsDefault = choice.IsDefault,
                    MinHeight = 32,
                    Padding = new Thickness(12, 6),
                    Background = Brushes.Transparent,
                    BorderBrush = actionBorderBrush,
                    BorderThickness = new Thickness(1)
                };
                AutomationProperties.SetName(button, choice.Text);
                button.Click += (_, _) => Close(choice.Id);
                actions.Children.Add(button);
                if (choice.IsDefault)
                    defaultButton = button;
            }
        }
        foreach (var button in actions.Children.OfType<Button>())
            button.Margin = new Thickness(7, 4, 0, 0);
        Opened += (_, _) => defaultButton.Focus();
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            if (choices != null)
                Close();
            else
                Close(buttons == MessageBoxButtons.YesNo ? defaultResult : MessageBoxResult.Ok);
        };
    }

    private static object CreateChoiceContent(MessageBoxChoice choice)
    {
        if (choice.Icon == null)
            return choice.Text;

        return new StackPanel
        {
            Orientation = global::Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            Children =
            {
                new Image
                {
                    Source = choice.Icon,
                    Width = 16,
                    Height = 16,
                    VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center
                },
                new TextBlock
                {
                    Text = choice.Text,
                    VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center
                }
            }
        };
    }

    private void AddItems(IReadOnlyList<MessageBoxItem> items)
    {
        var list = new StackPanel { Name = "MessageItems", Spacing = 12 };
        foreach (var item in items)
        {
            var row = new AvaloniaGrid
            {
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
                RowDefinitions = new RowDefinitions("Auto,Auto")
            };
            var name = new SelectableTextBlock
            {
                Text = "- " + item.Name,
                FontWeight = FontWeight.SemiBold,
                TextWrapping = TextWrapping.Wrap
            };
            var path = new SelectableTextBlock
            {
                Text = item.Description,
                Foreground = InfoForeground,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(10, 3, 0, 0)
            };
            AvaloniaGrid.SetRow(path, 1);
            ToolTip.SetTip(path, item.DescriptionToolTip);
            row.Children.Add(name);
            row.Children.Add(path);
            list.Children.Add(row);
        }
        this.FindControl<StackPanel>("MessageBlocks").Children.Insert(1, list);
    }

    private string SetMessage(string text)
    {
        var blocks = this.FindControl<StackPanel>("MessageBlocks");
        var position = 0;
        foreach (Match match in MessageContainerPattern.Matches(text))
        {
            AddPlainText(blocks, text[position..match.Index].TrimEnd('\r', '\n'));
            if (match.Groups["tone"].Success)
            {
                var section = CreateMessageText(match.Groups["text"].Value, false);
                section.Foreground = Brush.Parse(match.Groups["tone"].Value switch
                {
                    "warning" => FlowBlox.UICore.Utilities.ProjectStatePresentation.WarningColor,
                    "error" => FlowBlox.UICore.Utilities.ProjectStatePresentation.ConflictColor,
                    _ => FlowBlox.UICore.Utilities.ProjectStatePresentation.NeutralColor
                });
                blocks.Children.Add(section);
            }
            else
            {
                blocks.Children.Add(CreateMessageHint(
                    match.Groups["text"].Value,
                    match.Groups["icon"].Value,
                    match.Groups["kind"].Value == "warning"));
            }
            position = match.Index + match.Length;
        }
        AddPlainText(blocks, position == 0 ? text : text[position..].TrimStart('\r', '\n'));
        return MessageContainerPattern.Replace(text, "${text}");
    }

    private static void AddPlainText(StackPanel blocks, string text)
    {
        if (text.Length > 0)
            blocks.Children.Add(CreateMessageText(text, false));
    }

    private static AvaloniaGrid CreateMessageHint(string text, string iconName, bool warning)
    {
        var grid = new global::Avalonia.Controls.Grid
        {
            ColumnDefinitions = new ColumnDefinitions("18,*")
        };
        Control icon;
        if (warning || iconName == "bulb" || iconName == "alert")
        {
            icon = new global::Avalonia.Controls.Shapes.Path
            {
                Data = warning ? WarningGeometry : iconName == "alert" ? AlertGeometry : BulbGeometry,
                Fill = warning ? WarningBrush : iconName == "alert" ? AlertBrush : BulbBrush,
                Stretch = Stretch.Uniform,
                Width = 18,
                Height = 18,
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Top
            };
        }
        else
        {
            icon = new TextBlock
            {
                Text = "i",
                Foreground = InfoForeground,
                FontSize = 18,
                FontWeight = FontWeight.Bold,
                HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Center
            };
        }
        grid.Children.Add(icon);
        var content = CreateMessageText(text, true);
        if (warning)
            content.Foreground = WarningForeground;
        content.Margin = new Thickness(6, 0, 0, 0);
        global::Avalonia.Controls.Grid.SetColumn(content, 1);
        grid.Children.Add(content);
        return grid;
    }

    private static SelectableTextBlock CreateMessageText(string text, bool info)
    {
        var message = new SelectableTextBlock
        {
            FontSize = 13,
            TextWrapping = TextWrapping.Wrap,
            Foreground = info ? InfoForeground : Brushes.White,
            Inlines = new InlineCollection()
        };
        var linkBrush = LinkBrush;
        var hoverLinkBrush = HoverLinkBrush;
        var position = 0;
        foreach (var link in WebLinks.Find(text))
        {
            message.Inlines.Add(new Run(text[position..link.Start]));
            var label = new TextBlock
            {
                Text = text.Substring(link.Start, link.Length),
                FontFamily = message.FontFamily,
                FontSize = message.FontSize,
                Foreground = linkBrush,
                TextDecorations = TextDecorations.Underline,
                TextWrapping = TextWrapping.Wrap
            };
            var button = new HyperlinkButton
            {
                Content = label,
                FontFamily = message.FontFamily,
                FontSize = message.FontSize,
                MinHeight = 0,
                MinWidth = 0,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            ToolTip.SetTip(button, link.Uri.AbsoluteUri);
            button.PointerEntered += (_, _) => label.Foreground = hoverLinkBrush;
            button.PointerExited += (_, _) => label.Foreground = linkBrush;
            button.Click += (_, _) => OpenLink(link.Uri);
            // Embedded controls otherwise align their bottom edge with the text baseline.
            label.Measure(Size.Infinity);
            TextBlock.SetBaselineOffset(button, label.TextLayout.TextLines[0].Baseline);
            message.Inlines.Add(new InlineUIContainer
            {
                Child = button,
                BaselineAlignment = BaselineAlignment.Baseline
            });
            position = link.Start + link.Length;
        }
        message.Inlines.Add(new Run(text[position..]));
        return message;
    }

    private static void OpenLink(Uri uri)
    {
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to open a message-box web link.", exception);
        }
    }
}

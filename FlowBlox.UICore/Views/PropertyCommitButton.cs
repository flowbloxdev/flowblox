using Avalonia.Controls;
using Avalonia.Layout;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Presents the original persisted Apply/Save action preference using a native SplitButton.
/// </summary>
public sealed class PropertyCommitButton : StackPanel
{
    private readonly bool _save;
    private readonly Func<bool, bool, Task> _commit;
    private readonly string _optionName;
    private bool _unverified;

    public PropertyCommitButton(bool save, Func<bool, bool, Task> commit)
    {
        _save = save;
        _commit = commit;
        Orientation = Orientation.Horizontal;
        Spacing = 6;
        _optionName = save ? OptionsConstants.PropertyWindowSaveButtonSelection : OptionsConstants.PropertyWindowApplyButtonSelection;
        var options = FlowBloxOptions.GetOptionInstance();
        var splitOption = options.GetOption(save ? OptionsConstants.PropertyWindowEnableSaveSplitButton : OptionsConstants.PropertyWindowEnableApplySplitButton);
        var split = !bool.TryParse(splitOption?.Value, out var enabled) || enabled;
        var selected = options.GetOption(_optionName)?.Value;
        _unverified = string.IsNullOrEmpty(selected) ? !save : selected.EndsWith("WithoutVerification", StringComparison.OrdinalIgnoreCase);
        Name = save ? "SaveActions" : "ApplyActions";
        if (split)
        {
            var button = new SplitButton { MinWidth = 138, MinHeight = 32, Content = CreateContent(_unverified) };
            var items = new[] { CreateChoice(button, false), CreateChoice(button, true) };
            button.Flyout = new MenuFlyout { ItemsSource = items };
            button.Click += async (_, _) => await _commit(_save, _unverified);
            Children.Add(button);
        }
        else
        {
            AddButton(true);
            AddButton(false);
        }

        if (save && split)
        {
            // SplitButton has no default-button role. Keep Enter mapped to the selected Save action.
            var defaultButton = new Button
            {
                IsDefault = true,
                IsHitTestVisible = false,
                Focusable = false,
                Width = 0,
                Height = 0,
                Opacity = 0
            };
            defaultButton.Click += async (_, _) => await _commit(_save, _unverified);
            var splitButton = Children[0];
            Children.Clear();
            Children.Add(new Grid { Children = { splitButton, defaultButton } });
        }
    }

    private string Key(bool unverified) => (_save ? "Save" : "Apply") + (unverified ? "WithoutVerification" : string.Empty);

    private Control CreateContent(bool unverified)
    {
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        content.Children.Add(ActionImage.Create("FlowBlox.Image." + (unverified ? "ApplyUnverified" : _save ? "Save" : "Apply"), 14));
        content.Children.Add(new TextBlock { Text = PropertyWindowTexts.Get(Key(unverified)), VerticalAlignment = VerticalAlignment.Center });
        return content;
    }

    private MenuItem CreateChoice(SplitButton button, bool unverified)
    {
        var item = new MenuItem { Header = PropertyWindowTexts.Get(Key(unverified)), Icon = ActionImage.Create("FlowBlox.Image." + (unverified ? "ApplyUnverified" : _save ? "Save" : "Apply"), 14) };
        item.Click += (_, _) =>
        {
            _unverified = unverified;
            button.Content = CreateContent(unverified);
            var options = FlowBloxOptions.GetOptionInstance();
            var option = options.GetOption(_optionName);
            if (option != null && option.Value != Key(unverified))
            {
                option.Value = Key(unverified);
                options.Save();
            }
        };
        return item;
    }

    private void AddButton(bool unverified)
    {
        var button = new Button
        {
            Content = CreateContent(unverified),
            MinHeight = 32,
            IsDefault = _save && unverified == _unverified,
            Classes = { "dialog-action" }
        };
        button.Click += async (_, _) => await _commit(_save, unverified);
        Children.Add(button);
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Automation;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Util.Resources;
using SelectionDropDownControlResources = FlowBlox.UICore.Resources.ClassResources.SelectionDropDownControl;

namespace FlowBlox.UICore.Utilities
{
    /// <summary>
    /// A value selector with a shared menu popup, optional groups and selection marks.
    /// </summary>
    public class SelectionDropDownControl : ToggleButton
    {
        public static readonly DependencyProperty ItemsSourceProperty = DependencyProperty.Register(
            nameof(ItemsSource), typeof(IReadOnlyList<SelectionDropDown.Item>), typeof(SelectionDropDownControl),
            new PropertyMetadata(null, OnValueChanged));

        public static readonly DependencyProperty SelectedValueProperty = DependencyProperty.Register(
            nameof(SelectedValue), typeof(object), typeof(SelectionDropDownControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

        public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.Register(
            nameof(Placeholder), typeof(string), typeof(SelectionDropDownControl), new PropertyMetadata(string.Empty, OnValueChanged));

        public static readonly DependencyProperty IsSuggestionProperty = DependencyProperty.Register(
            nameof(IsSuggestion), typeof(bool), typeof(SelectionDropDownControl),
            new PropertyMetadata(false, OnValueChanged));

        public static readonly DependencyProperty StatusProperty = DependencyProperty.Register(
            nameof(Status), typeof(FlowBloxComboBoxStatus), typeof(SelectionDropDownControl),
            new PropertyMetadata(null, OnStatusChanged));

        private static readonly DependencyPropertyKey HasMatchingSuggestionPropertyKey = DependencyProperty.RegisterReadOnly(
            nameof(HasMatchingSuggestion), typeof(bool), typeof(SelectionDropDownControl), new PropertyMetadata(false));

        public static readonly DependencyProperty HasMatchingSuggestionProperty = HasMatchingSuggestionPropertyKey.DependencyProperty;

        private readonly TextBlock _label = new()
        {
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        private readonly Border _suggestionBadge;
        private readonly Image _statusIcon = new()
        {
            Visibility = Visibility.Collapsed,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 0, 0),
            SnapsToDevicePixels = true
        };

        static SelectionDropDownControl()
        {
            ToolTipProperty.OverrideMetadata(typeof(SelectionDropDownControl),
                new FrameworkPropertyMetadata(null, null, ResolveToolTip));
        }

        public SelectionDropDownControl()
        {
            _suggestionBadge = new Border
            {
                Visibility = Visibility.Collapsed,
                Child = new TextBlock
                {
                    Text = FlowBloxResourceUtil.GetLocalizedString("SuggestionBadge", typeof(SelectionDropDownControlResources)),
                    FontSize = 10,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            _suggestionBadge.SetResourceReference(StyleProperty, "FlowBlox.SuggestionBadge");
            var content = new DockPanel();
            DockPanel.SetDock(_statusIcon, Dock.Right);
            content.Children.Add(_statusIcon);
            var arrow = new TextBlock { Text = "\u25be", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(arrow, Dock.Right);
            content.Children.Add(arrow);
            DockPanel.SetDock(_suggestionBadge, Dock.Left);
            content.Children.Add(_suggestionBadge);
            content.Children.Add(_label);
            Content = content;
            ToolTipService.SetShowOnDisabled(this, true);
            ToolTipService.SetShowOnDisabled(_statusIcon, true);
            Unloaded += (_, _) => CloseDropDown();
            IsEnabledChanged += (_, _) => { if (!IsEnabled) CloseDropDown(); };
        }

        public IReadOnlyList<SelectionDropDown.Item>? ItemsSource
        {
            get => (IReadOnlyList<SelectionDropDown.Item>?)GetValue(ItemsSourceProperty);
            set => SetValue(ItemsSourceProperty, value);
        }

        public object? SelectedValue
        {
            get => GetValue(SelectedValueProperty);
            set => SetValue(SelectedValueProperty, value);
        }

        public string Placeholder
        {
            get => (string)GetValue(PlaceholderProperty);
            set => SetValue(PlaceholderProperty, value);
        }

        public bool IsSuggestion
        {
            get => (bool)GetValue(IsSuggestionProperty);
            set => SetValue(IsSuggestionProperty, value);
        }

        public bool HasMatchingSuggestion => (bool)GetValue(HasMatchingSuggestionProperty);

        public FlowBloxComboBoxStatus? Status
        {
            get => (FlowBloxComboBoxStatus?)GetValue(StatusProperty);
            set => SetValue(StatusProperty, value);
        }

        public ContextMenu? DropDownMenu { get; private set; }
        public event EventHandler? SelectionChanged;

        private static void OnValueChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
        {
            var control = (SelectionDropDownControl)target;
            var selected = control.ItemsSource?.FirstOrDefault(item => Equals(item.Value, control.SelectedValue));
            var matchesSuggestion = control.IsSuggestion && selected?.Value != null;
            control.SetValue(HasMatchingSuggestionPropertyKey, matchesSuggestion);
            control._suggestionBadge.Visibility = control.IsSuggestion ? Visibility.Visible : Visibility.Collapsed;
            control._label.Text = control.IsSuggestion && !matchesSuggestion
                ? FlowBloxResourceUtil.GetLocalizedString("SelectSuggestion", typeof(SelectionDropDownControlResources))
                : selected?.Display ?? control.Placeholder;
            if (args.Property == IsSuggestionProperty)
            {
                control.CoerceValue(ToolTipProperty);
                if (control.IsSuggestion)
                    AutomationProperties.SetName(control, FlowBloxResourceUtil.GetLocalizedString("SelectSuggestion", typeof(SelectionDropDownControlResources)));
            }
            if (control.IsSuggestion && !matchesSuggestion)
                control._label.SetResourceReference(TextBlock.ForegroundProperty, "FlowBlox.Brush.MutedText");
            else
                control._label.ClearValue(TextBlock.ForegroundProperty);
            if (args.Property == SelectedValueProperty && !Equals(args.OldValue, args.NewValue))
                control.SelectionChanged?.Invoke(control, EventArgs.Empty);
        }

        private static void OnStatusChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
        {
            var control = (SelectionDropDownControl)target;
            var status = control.Status;
            var icon = control._statusIcon;
            if (status != null && status.Icon.TryCreateSKImage(out var image))
            {
                icon.Source = SkiaWpfImageHelper.ConvertToImageSource(image);
                icon.Width = status.Icon.Size;
                icon.Height = status.Icon.Size;
                icon.Visibility = Visibility.Visible;
            }
            else
            {
                icon.Source = null;
                icon.Visibility = Visibility.Collapsed;
            }

            icon.ToolTip = status?.Message;
            AutomationProperties.SetHelpText(control, status?.Message ?? string.Empty);
            control.CoerceValue(ToolTipProperty);
        }

        private static object? ResolveToolTip(DependencyObject target, object? tooltip)
        {
            var control = (SelectionDropDownControl)target;
            if (tooltip != null)
                return tooltip;
            if (!string.IsNullOrWhiteSpace(control.Status?.Message))
                return control.Status.Message;

            return control.IsSuggestion
                ? FlowBloxResourceUtil.GetLocalizedString("SuggestionTooltip", typeof(SelectionDropDownControlResources))
                : null;
        }

        protected override void OnChecked(RoutedEventArgs args)
        {
            base.OnChecked(args);
            if (!IsEnabled || !IsHitTestVisible || ItemsSource == null)
            {
                SetCurrentValue(IsCheckedProperty, false);
                return;
            }
            var menu = SelectionDropDown.CreateMenu(this, ItemsSource);
            DropDownMenu = menu;
            menu.Closed += (_, _) =>
            {
                if (ReferenceEquals(DropDownMenu, menu))
                    SetCurrentValue(IsCheckedProperty, false);
            };
            menu.IsOpen = true;
        }

        protected override void OnUnchecked(RoutedEventArgs args)
        {
            base.OnUnchecked(args);
            CloseDropDown();
        }

        private void CloseDropDown()
        {
            if (DropDownMenu != null)
                DropDownMenu.IsOpen = false;
            SetCurrentValue(IsCheckedProperty, false);
        }

        protected override void OnKeyDown(KeyEventArgs args)
        {
            var key = args.Key == Key.System ? args.SystemKey : args.Key;
            if (key == Key.F4 || (key == Key.Down && Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)))
            {
                SetCurrentValue(IsCheckedProperty, IsChecked != true);
                args.Handled = true;
                return;
            }
            if (key == Key.Escape)
            {
                CloseDropDown();
                args.Handled = true;
                return;
            }
            base.OnKeyDown(args);
        }
    }
}

using FlowBlox.Core.Attributes;
using ICSharpCode.AvalonEdit;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace FlowBlox.UICore.Factory.PropertyView;

internal static class MultilineEditorBehavior
{
    private const double SingleLineHeight = 24;

    private static readonly DependencyProperty HorizontalScrollbarVisibilityProperty = DependencyProperty.RegisterAttached(
        "ComputedHorizontalScrollbarVisibility",
        typeof(Visibility),
        typeof(MultilineEditorBehavior),
        new PropertyMetadata(Visibility.Collapsed, OnHorizontalScrollbarVisibilityChanged));

    public static readonly DependencyProperty IsMultilineProperty = DependencyProperty.RegisterAttached(
        "IsMultiline",
        typeof(bool),
        typeof(MultilineEditorBehavior),
        new PropertyMetadata(false, OnIsMultilineChanged));

    public static bool GetIsMultiline(DependencyObject target) => (bool)target.GetValue(IsMultilineProperty);

    public static void SetIsMultiline(DependencyObject target, bool value) => target.SetValue(IsMultilineProperty, value);

    public static FrameworkElement Configure(FrameworkElement editor, object target, FlowBloxTextBoxAttribute attribute)
    {
        var container = ResizableControlContainer.Create(editor);
        var grip = container.Children.OfType<ResizeGrip>().Single();
        grip.SetBinding(UIElement.VisibilityProperty, new Binding
        {
            Source = editor,
            Path = new PropertyPath(IsMultilineProperty),
            Converter = new BooleanToVisibilityConverter()
        });

        if (string.IsNullOrWhiteSpace(attribute.IsMultilineMember))
        {
            SetIsMultiline(editor, attribute.MultiLine);
            Apply(editor, attribute.MultiLine);
        }
        else
        {
            var property = target.GetType().GetProperty(attribute.IsMultilineMember);
            if (property?.PropertyType != typeof(bool))
                throw new InvalidOperationException($"Multiline member '{attribute.IsMultilineMember}' must be a boolean property.");

            BindingOperations.SetBinding(editor, IsMultilineProperty, new Binding(attribute.IsMultilineMember)
            {
                Source = target,
                Mode = BindingMode.OneWay
            });
            Apply(editor, GetIsMultiline(editor));
        }

        editor.Loaded += OnEditorLoaded;
        editor.Unloaded += OnEditorUnloaded;
        editor.PreviewKeyDown += OnPreviewKeyDown;
        DataObject.AddPastingHandler(editor, OnPaste);
        ParentScrollViewerMouseWheelForwarder.Register(editor);
        return container;
    }

    private static void OnIsMultilineChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        Apply((FrameworkElement)target, (bool)args.NewValue);
    }

    private static void Apply(FrameworkElement editor, bool multiline)
    {
        if (multiline)
            editor.Height = double.NaN;
        else
            UpdateSingleLineHeight(editor);
        if (editor is TextEditor code)
        {
            code.ShowLineNumbers = multiline;
            code.VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden;
        }
        else if (editor is TextBox text)
        {
            text.AcceptsReturn = multiline;
            text.VerticalScrollBarVisibility = multiline ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden;
        }
    }

    private static void OnEditorLoaded(object sender, RoutedEventArgs args)
    {
        var editor = (FrameworkElement)sender;
        var viewer = FindScrollViewer(editor);
        if (viewer == null)
            return;

        BindingOperations.SetBinding(editor, HorizontalScrollbarVisibilityProperty, new Binding
        {
            Source = viewer,
            Path = new PropertyPath(ScrollViewer.ComputedHorizontalScrollBarVisibilityProperty),
            Mode = BindingMode.OneWay
        });
    }

    private static void OnEditorUnloaded(object sender, RoutedEventArgs args)
    {
        BindingOperations.ClearBinding((FrameworkElement)sender, HorizontalScrollbarVisibilityProperty);
    }

    private static ScrollViewer FindScrollViewer(DependencyObject control)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(control); index++)
        {
            var child = VisualTreeHelper.GetChild(control, index);
            if (child is ScrollViewer viewer)
                return viewer;
            var nested = FindScrollViewer(child);
            if (nested != null)
                return nested;
        }
        return null;
    }

    private static void OnHorizontalScrollbarVisibilityChanged(DependencyObject target, DependencyPropertyChangedEventArgs args)
    {
        if (!GetIsMultiline(target))
            UpdateSingleLineHeight((FrameworkElement)target);
    }

    private static void UpdateSingleLineHeight(FrameworkElement editor)
    {
        var hasScrollbar = (Visibility)editor.GetValue(HorizontalScrollbarVisibilityProperty) == Visibility.Visible;
        editor.Height = SingleLineHeight + (hasScrollbar ? SystemParameters.HorizontalScrollBarHeight : 0);
    }

    private static void OnPreviewKeyDown(object sender, KeyEventArgs args)
    {
        if (!GetIsMultiline((DependencyObject)sender) && args.Key == Key.Enter)
            args.Handled = true;
    }

    private static void OnPaste(object sender, DataObjectPastingEventArgs args)
    {
        if (GetIsMultiline((DependencyObject)sender)
            || !args.DataObject.GetDataPresent(DataFormats.UnicodeText))
            return;

        var text = args.DataObject.GetData(DataFormats.UnicodeText) as string;
        if (text?.Contains('\r') == true || text?.Contains('\n') == true)
            args.DataObject = new DataObject(DataFormats.UnicodeText, text.ReplaceLineEndings(" "));
    }
}

using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Controls.Shapes;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Resources;

namespace FlowBlox.UICore.Avalonia.PopUp.Views;

public partial class ComponentPopupWindow : Window
{
    private static readonly IBrush ActiveStepBrush = Brush.Parse("#1E7EDF");
    private static readonly IBrush InactiveStepBrush = Brush.Parse("#CFD8E2");
    private readonly ComponentPopupContent _content;
    private Bitmap? _image;
    private int _currentIndex;

    public ComponentPopupWindow(ComponentPopupContent content)
    {
        if (content.Items.Count == 0)
            throw new ArgumentException("Guidance must contain at least one step.", nameof(content));

        _content = content;
        InitializeComponent();
        Title = content.Title;
        ShowCurrentItem();
    }

    private static string Text(string key) =>
        FlowBloxResourceUtil.GetLocalizedString(key, typeof(ComponentPopupWindowResources));

    private void PreviousButton_Click(object? sender, RoutedEventArgs args)
    {
        if (_currentIndex == 0)
            return;
        _currentIndex--;
        ShowCurrentItem();
    }

    private void NextButton_Click(object? sender, RoutedEventArgs args)
    {
        if (_currentIndex == _content.Items.Count - 1)
        {
            Close(true);
            return;
        }
        _currentIndex++;
        ShowCurrentItem();
    }

    private void ShowCurrentItem()
    {
        var item = _content.Items[_currentIndex];
        HeadlineTextBlock.Text = item.Headline;
        DescriptionMarkdown.Markdown = item.Description ?? string.Empty;
        StepImage.Source = null;
        _image?.Dispose();
        _image = null;
        if (item.Image != null)
        {
            using var stream = new MemoryStream(item.Image);
            _image = new Bitmap(stream);
        }
        StepImage.Source = _image;
        StepImage.IsVisible = _image != null;
        ImagePlaceholder.IsVisible = _image == null;
        PreviousButton.IsVisible = _currentIndex > 0;
        var last = _currentIndex == _content.Items.Count - 1;
        NextButtonTextBlock.Text = Text(last ? "Button_Close" : "Button_Next");
        NextButtonIcon.ResourceKey = last ? "FlowBlox.Image.Apply" : "FlowBlox.Image.Back";
        NextButtonIcon.RenderTransform = new RotateTransform(last ? 0 : 180);
        StepIndicator.Children.Clear();
        for (var index = 0; index < _content.Items.Count; index++)
        {
            StepIndicator.Children.Add(new Ellipse
            {
                Width = 9,
                Height = 9,
                Fill = index == _currentIndex ? ActiveStepBrush : InactiveStepBrush
            });
        }
    }

    protected override void OnClosed(EventArgs args)
    {
        StepImage.Source = null;
        _image?.Dispose();
        base.OnClosed(args);
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace FlowBlox.UICore.Avalonia.Views;

/// <summary>
/// Fits guidance screenshots and provides anchored zoom, keyboard navigation and drag panning.
/// </summary>
public partial class ZoomableImageView : UserControl
{
    public static readonly StyledProperty<IImage?> SourceProperty =
        AvaloniaProperty.Register<ZoomableImageView, IImage?>(nameof(Source));

    private const double MaximumScale = 4;
    private double _scale = 1;
    private bool _isFitted = true;
    private Point? _dragStart;
    private Vector _dragOffsets;
    private IPointer? _dragPointer;
    private MouseButton _dragButton;

    public ZoomableImageView()
    {
        InitializeComponent();
        ImageScroller.AddHandler(PointerWheelChangedEvent, MouseWheel, RoutingStrategies.Tunnel);
        ImageScroller.AddHandler(PointerPressedEvent, MouseDown, RoutingStrategies.Tunnel);
        ImageScroller.AddHandler(PointerMovedEvent, MouseMove, RoutingStrategies.Tunnel);
        ImageScroller.AddHandler(PointerReleasedEvent, MouseUp, RoutingStrategies.Tunnel);
        ImageScroller.AddHandler(KeyDownEvent, ImageKeyDown, RoutingStrategies.Tunnel);
        ImageScroller.PointerCaptureLost += (_, _) => StopPanning();
        ImageScroller.SizeChanged += (_, _) =>
        {
            if (_isFitted)
                ResetToFit();
        };
    }

    public IImage? Source
    {
        get => GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    private double FitScale => Source == null ? 1 : Math.Min(1, Math.Min(
        Math.Max(1, ImageScroller.Bounds.Width - 2) / Source.Size.Width,
        Math.Max(1, ImageScroller.Bounds.Height - 2) / Source.Size.Height));

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SourceProperty && Picture != null)
        {
            StopPanning();
            Picture.Source = Source;
            ResetToFit();
        }
    }

    public void ResetToFit()
    {
        _isFitted = true;
        if (Source == null || ImageScroller.Bounds.Width <= 0 || ImageScroller.Bounds.Height <= 0)
            return;

        SetScale(FitScale);
        ImageScroller.Offset = default;
        ImageScroller.Cursor = new Cursor(StandardCursorType.Arrow);
    }

    private void SetScale(double scale)
    {
        _scale = scale;
        Picture.Width = Source!.Size.Width * scale;
        Picture.Height = Source.Size.Height * scale;
    }

    private void Zoom(double factor, Point anchor)
    {
        if (Source == null || Picture.Bounds.Width <= 0 || Picture.Bounds.Height <= 0)
            return;

        var imagePoint = ImageScroller.TranslatePoint(anchor, Picture);
        if (imagePoint == null)
            return;

        var relativeX = Math.Clamp(imagePoint.Value.X / Picture.Bounds.Width, 0, 1);
        var relativeY = Math.Clamp(imagePoint.Value.Y / Picture.Bounds.Height, 0, 1);
        var scale = Math.Clamp(_scale * factor, FitScale, MaximumScale);
        _isFitted = scale <= FitScale;
        SetScale(scale);
        ImageScroller.UpdateLayout();
        var origin = Picture.TranslatePoint(default, ImageScroller) ?? default;
        ImageScroller.Offset += new Vector(
            origin.X + relativeX * Picture.Bounds.Width - anchor.X,
            origin.Y + relativeY * Picture.Bounds.Height - anchor.Y);
        ImageScroller.Cursor = new Cursor(_isFitted ? StandardCursorType.Arrow : StandardCursorType.Hand);
    }

    private static bool IsScrollBar(object? source) =>
        source is Visual visual && (visual is ScrollBar || visual.GetVisualAncestors().Any(parent => parent is ScrollBar));

    private void MouseWheel(object? sender, PointerWheelEventArgs args)
    {
        if (Source == null || IsScrollBar(args.Source))
            return;

        Zoom(Math.Pow(1.2, args.Delta.Y), args.GetPosition(ImageScroller));
        args.Handled = true;
    }

    private void MouseDown(object? sender, PointerPressedEventArgs args)
    {
        if (Source == null || IsScrollBar(args.Source))
            return;

        ImageScroller.Focus();
        var kind = args.GetCurrentPoint(ImageScroller).Properties.PointerUpdateKind;
        if (kind == PointerUpdateKind.LeftButtonPressed && args.ClickCount == 2)
        {
            ResetToFit();
            args.Handled = true;
            return;
        }
        if (kind is not PointerUpdateKind.LeftButtonPressed and not PointerUpdateKind.MiddleButtonPressed ||
            (ImageScroller.Extent.Width <= ImageScroller.Viewport.Width && ImageScroller.Extent.Height <= ImageScroller.Viewport.Height))
            return;

        _dragStart = args.GetPosition(ImageScroller);
        _dragOffsets = ImageScroller.Offset;
        _dragButton = kind == PointerUpdateKind.LeftButtonPressed ? MouseButton.Left : MouseButton.Middle;
        _dragPointer = args.Pointer;
        _dragPointer.Capture(ImageScroller);
        ImageScroller.Cursor = new Cursor(StandardCursorType.SizeAll);
        args.Handled = true;
    }

    private void MouseMove(object? sender, PointerEventArgs args)
    {
        if (_dragStart == null || _dragPointer != args.Pointer)
            return;

        ImageScroller.Offset = _dragOffsets - (args.GetPosition(ImageScroller) - _dragStart.Value);
        args.Handled = true;
    }

    private void MouseUp(object? sender, PointerReleasedEventArgs args)
    {
        if (_dragStart == null || args.InitialPressMouseButton != _dragButton)
            return;

        StopPanning();
        args.Handled = true;
    }

    private void StopPanning()
    {
        _dragStart = null;
        var pointer = _dragPointer;
        _dragPointer = null;
        pointer?.Capture(null);
        ImageScroller.Cursor = new Cursor(_isFitted ? StandardCursorType.Arrow : StandardCursorType.Hand);
    }

    private void ImageKeyDown(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Home)
            ResetToFit();
        else if (args.Key is Key.Add or Key.OemPlus)
            Zoom(1.2, new Point(ImageScroller.Bounds.Width / 2, ImageScroller.Bounds.Height / 2));
        else if (args.Key is Key.Subtract or Key.OemMinus)
            Zoom(1 / 1.2, new Point(ImageScroller.Bounds.Width / 2, ImageScroller.Bounds.Height / 2));
        else
            return;
        args.Handled = true;
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        ResetToFit();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        StopPanning();
        base.OnDetachedFromVisualTree(args);
    }
}

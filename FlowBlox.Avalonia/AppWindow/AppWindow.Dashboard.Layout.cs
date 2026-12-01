using System;
using System.Collections.Specialized;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using FlowBlox.AvaloniaDesktop.Persistence.Dashboard;
using FlowBlox.AvaloniaDesktop.ViewModels;
using FlowBlox.Core.Logging;

namespace FlowBlox.AppWindow;

public partial class AppWindow
{
    private DashboardLayout _shortcutLayout;
    private Thumb _shortcutResizeThumb;
    private Point _shortcutResizeLocalStart;
    private Point _shortcutResizeWindowStart;
    private double _shortcutResizeStartWidth;
    private double _shortcutResizeStartHeight;

    private void InitializeShortcutLayout()
    {
        _shortcutLayout = DashboardLayoutStore.Load();
        ShortcutSections.CollectionChanged += ShortcutSections_CollectionChanged;
        this.FindControl<ScrollViewer>("Shortcuts").SizeChanged += ShortcutViewport_SizeChanged;
        this.FindControl<ScrollViewer>("Shortcuts").ScrollChanged += ShortcutViewport_ScrollChanged;
    }

    private void DisposeShortcutLayout()
    {
        ShortcutSections.CollectionChanged -= ShortcutSections_CollectionChanged;
        this.FindControl<ScrollViewer>("Shortcuts").SizeChanged -= ShortcutViewport_SizeChanged;
        this.FindControl<ScrollViewer>("Shortcuts").ScrollChanged -= ShortcutViewport_ScrollChanged;
    }

    private void ShortcutSections_CollectionChanged(object sender, NotifyCollectionChangedEventArgs args)
    {
        foreach (var section in args.NewItems?.OfType<ProjectShortcutSection>() ?? [])
        {
            section.Height = _shortcutLayout.Height;
            section.Width = section.TechnicalName != null && _shortcutLayout.Widths.TryGetValue(section.TechnicalName, out var width)
                ? width
                : DashboardLayout.DefaultWidth;
            section.MaximumWidth = GetShortcutMaximumWidth();
            section.IsVisible = !_shortcutLayout.HiddenSections.Contains(section.TechnicalName);
        }
    }

    private double GetShortcutMaximumWidth()
    {
        var viewer = this.FindControl<ScrollViewer>("Shortcuts");
        var available = viewer.Viewport.Width > 0 ? viewer.Viewport.Width : viewer.Bounds.Width;
        return available > 0
            ? Math.Clamp(available - 16, DashboardLayout.MinimumWidth, DashboardLayout.MaximumWidth)
            : DashboardLayout.MaximumWidth;
    }

    private void ShortcutViewport_SizeChanged(object sender, SizeChangedEventArgs args)
    {
        foreach (var section in ShortcutSections)
            section.MaximumWidth = GetShortcutMaximumWidth();
    }

    private void ShortcutViewport_ScrollChanged(object sender, ScrollChangedEventArgs args)
    {
        if (args.ViewportDelta.X != 0)
            ShortcutViewport_SizeChanged(sender, null);
    }

    private void ShortcutResize_DragStarted(object sender, VectorEventArgs args)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not ProjectShortcutSection section)
            return;
        _shortcutResizeThumb = thumb;
        _shortcutResizeLocalStart = new Point(args.Vector.X, args.Vector.Y);
        _shortcutResizeWindowStart = thumb.TranslatePoint(_shortcutResizeLocalStart, this) ?? default;
        _shortcutResizeStartWidth = Math.Min(section.Width, section.MaximumWidth);
        _shortcutResizeStartHeight = _shortcutLayout.Height;
    }

    private Vector GetShortcutDragDelta(Thumb thumb, VectorEventArgs args)
    {
        // Thumb coordinates move when wrapping or changing the height of earlier rows.
        // Reconstruct the pointer position in the window so one gesture stays stable.
        var pointer = thumb.TranslatePoint(_shortcutResizeLocalStart + args.Vector, this)
            ?? _shortcutResizeWindowStart;
        return pointer - _shortcutResizeWindowStart;
    }

    private void ShortcutWidth_DragDelta(object sender, VectorEventArgs args)
    {
        if (sender is Thumb thumb && ReferenceEquals(thumb, _shortcutResizeThumb)
            && thumb.DataContext is ProjectShortcutSection section)
        {
            var width = _shortcutResizeStartWidth + GetShortcutDragDelta(thumb, args).X;
            ResizeShortcutWidth(section, width - Math.Min(section.Width, section.MaximumWidth));
        }
    }

    private void ShortcutHeight_DragDelta(object sender, VectorEventArgs args)
    {
        if (sender is Thumb thumb && ReferenceEquals(thumb, _shortcutResizeThumb))
        {
            var height = _shortcutResizeStartHeight + GetShortcutDragDelta(thumb, args).Y;
            ResizeShortcutHeight(height - _shortcutLayout.Height);
        }
    }

    private void ResizeShortcutWidth(ProjectShortcutSection section, double delta)
    {
        section.Width = Math.Clamp(Math.Min(section.Width, section.MaximumWidth) + delta,
            DashboardLayout.MinimumWidth, section.MaximumWidth);
        if (!string.IsNullOrWhiteSpace(section.TechnicalName))
            _shortcutLayout.Widths[section.TechnicalName] = section.Width;
    }

    private void ResizeShortcutHeight(double delta)
    {
        _shortcutLayout.Height = Math.Clamp(_shortcutLayout.Height + delta,
            DashboardLayout.MinimumHeight, DashboardLayout.MaximumHeight);
        foreach (var section in ShortcutSections)
            section.Height = _shortcutLayout.Height;
    }

    private void ShortcutResize_DragCompleted(object sender, VectorEventArgs args)
    {
        _shortcutResizeThumb = null;
        SaveShortcutLayout();
    }

    private void ShortcutResize_KeyDown(object sender, KeyEventArgs args)
    {
        if (sender is not Thumb thumb || thumb.DataContext is not ProjectShortcutSection section)
            return;
        if (thumb.Name == "ResizeBoxWidth" && args.Key is Key.Left or Key.Right)
            ResizeShortcutWidth(section, args.Key == Key.Right ? 10 : -10);
        else if (thumb.Name == "ResizeBoxHeight" && args.Key is Key.Up or Key.Down)
            ResizeShortcutHeight(args.Key == Key.Down ? 10 : -10);
        else
            return;
        args.Handled = true;
        SaveShortcutLayout();
    }

    private void SaveShortcutLayout()
    {
        try
        {
            DashboardLayoutStore.Save(_shortcutLayout);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to save dashboard layout.", exception);
        }
    }
}

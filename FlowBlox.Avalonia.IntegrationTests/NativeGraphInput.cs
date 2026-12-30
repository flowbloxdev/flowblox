using System;
using System.Threading;
using Avalonia;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Controls;
using FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private static int _graphPointerId;

    private static Pointer PressNativeGraph(InputElement source, ProjectGraphCanvas canvas, Point point, KeyModifiers modifiers = KeyModifiers.None, MouseButton button = MouseButton.Left)
    {
        var pointer = new Pointer(Interlocked.Increment(ref _graphPointerId), PointerType.Mouse, true);
        var properties = button == MouseButton.Middle
            ? new PointerPointProperties(RawInputModifiers.MiddleMouseButton, PointerUpdateKind.MiddleButtonPressed)
            : new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed);
        source.RaiseEvent(new PointerPressedEventArgs(source, pointer, TopLevel.GetTopLevel(canvas)!, RootPoint(canvas, point), 0,
            properties, modifiers));
        return pointer;
    }

    private static void MoveNativeGraph(ProjectGraphCanvas canvas, Pointer pointer, Point point)
    {
        canvas.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, canvas, pointer, TopLevel.GetTopLevel(canvas)!, RootPoint(canvas, point), 0,
            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
    }

    private static void ReleaseNativeGraph(ProjectGraphCanvas canvas, Pointer pointer, Point point)
    {
        canvas.RaiseEvent(new PointerReleasedEventArgs(canvas, pointer, TopLevel.GetTopLevel(canvas)!, RootPoint(canvas, point), 0,
            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
    }

    private static Point RootPoint(ProjectGraphCanvas canvas, Point point) =>
        canvas.TranslatePoint(point, TopLevel.GetTopLevel(canvas)!).Value;
}

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.Core.Util;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.Shared.Interfaces;
using Native = FlowBlox.UICore.Avalonia.PopUp.Views.ComponentPopupWindow;
using NativeImage = FlowBlox.UICore.Avalonia.Views.ZoomableImageView;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeGuidanceAsync(Action<bool, string> check, string directory, bool checkOnboarding = true)
    {
        var provider = FlowBloxServiceLocator.Instance.GetServices<IComponentPopupProvider>()
            .Single(candidate => candidate.TargetType == typeof(WebBrowserFlowBlock));
        var entry = _window.Menus.SelectMany(menu => menu.DropDownItems)
            .SelectMany(menu => menu.DropDownItems)
            .Single(item => Equals(item.Tag, typeof(WebBrowserFlowBlock)));
        var before = FlowBloxOptions.GetOptionInstance().GetOption(provider.OptionKey)?.Value;
        var baselineContent = provider.CreateQuickStartContent();
        var baseline = new FlowBlox.UICore.PopUp.Views.ComponentPopupWindow(baselineContent.Title, baselineContent.Items);
        baseline.ContentRendered += (_, _) =>
        {
            SaveMenuImage(directory, baseline, "wpf-guidance-browser-baseline.png");
            baseline.Close();
        };
        FlowBlox.AvaloniaDesktop.Interop.Wpf.WpfDialogHost.ShowDialog(baseline, _window);
        entry.Execute(null);
        var popup = (Native)await WaitForOptionsChildAsync(_window);
        try
        {
            var view = popup.FindControl<NativeImage>("StepImage");
            var picture = view.FindControl<Image>("Picture");
            var scroller = view.FindControl<ScrollViewer>("ImageScroller");
            await WaitNativePropertyAsync(() => picture.Bounds.Width > 0);
            check(popup.Owner == _window && view.Source != null &&
                  scroller.Extent.Width <= scroller.Viewport.Width + 1 &&
                  scroller.Extent.Height <= scroller.Viewport.Height + 1,
                "Help opens native owned guidance and fits its original PNG without initial scrolling");
            SaveNativeOptionsImage(popup, Path.Combine(directory, "native-guidance-browser.png"));
            var fittedWidth = picture.Width;
            var pointer = new Pointer(9001, PointerType.Mouse, true);
            var center = new Point(scroller.Bounds.Width / 2, scroller.Bounds.Height / 2);
            var rootPoint = scroller.TranslatePoint(center, popup).Value;
            picture.RaiseEvent(new PointerWheelEventArgs(picture, pointer, popup, rootPoint, 0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other), KeyModifiers.None, new Vector(0, 40)));
            popup.UpdateLayout();
            check(picture.Width > fittedWidth && Math.Abs(picture.Width - view.Source.Size.Width * 4) < 1,
                "Native guidance wheel zoom anchors the image and caps magnification at 400 percent");
            var offset = scroller.Offset;
            scroller.RaiseEvent(new PointerPressedEventArgs(scroller, pointer, popup, rootPoint, 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None));
            scroller.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, scroller, pointer, popup,
                rootPoint - new Vector(25, 20), 0,
                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
            scroller.RaiseEvent(new PointerReleasedEventArgs(scroller, pointer, popup, rootPoint, 0,
                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
            check(scroller.Offset.X > offset.X && scroller.Offset.Y > offset.Y && pointer.Captured == null,
                "Dragging a zoomed guidance image pans both axes and releases pointer capture");
            scroller.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Home });
            popup.UpdateLayout();
            check(Math.Abs(picture.Width - fittedWidth) < 1 && scroller.Offset == default,
                "Home restores fit and clears the guidance image's scroll offsets");
            var firstSize = view.Source.Size;
            ClickOptionsButton(popup, "NextButton");
            popup.UpdateLayout();
            check(popup.FindControl<Button>("PreviousButton").IsVisible &&
                  scroller.Extent.Width <= scroller.Viewport.Width + 1,
                "Advancing guidance resets image zoom and exposes Back");
            ClickOptionsButton(popup, "PreviousButton");
            check(view.Source.Size == firstSize && !popup.FindControl<Button>("PreviousButton").IsVisible,
                "Guidance Back returns to the first image and hides the unavailable previous action");
            while (popup.IsVisible)
                ClickOptionsButton(popup, "NextButton");
            check(FlowBloxOptions.GetOptionInstance().GetOption(provider.OptionKey)?.Value == before,
                "Finishing manual Help guidance preserves the component onboarding state");
        }
        finally
        {
            if (popup.IsVisible)
                popup.Close();
        }

        if (!checkOnboarding)
            return;

        var service = FlowBloxServiceLocator.Instance.GetService<IComponentGuidanceService>();
        var target = new WebBrowserFlowBlock();
        provider.CreateContent(target, force: true);
        var option = FlowBloxOptions.GetOptionInstance().GetOption(provider.OptionKey);
        option.Value = bool.FalseString;
        var showing = service.ShowAsync(target);
        popup = (Native)await WaitForOptionsChildAsync(_window);
        popup.Close();
        await showing;
        check(!option.GetValueBoolean(), "Closing onboarding before completion retains its incomplete state");
        showing = service.ShowAsync(target);
        popup = (Native)await WaitForOptionsChildAsync(_window);
        while (popup.IsVisible)
            ClickOptionsButton(popup, "NextButton");
        await showing;
        check(option.GetValueBoolean() && !await service.ShowAsync(target),
            "Finishing component onboarding persists completion and suppresses automatic redisplay");
        showing = service.ShowAsync(target, force: true);
        popup = (Native)await WaitForOptionsChildAsync(_window);
        check(popup.Owner == _window, "Forced guidance remains available after onboarding completion");
        popup.Close();
        await showing;
    }
}

using System;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.AvaloniaDesktop.Commands;
using FlowBlox.AvaloniaDesktop.Services;
using FlowBlox.Core.DependencyInjection;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckGenericNotificationInteractionsAsync(Action<bool, string> check)
    {
        var notifications = FlowBloxServiceLocator.Instance.GetService<IAppNotificationService>();
        var completion = new TaskCompletionSource();
        var firstCalls = 0;
        var secondCalls = 0;
        var requestedValue = false;
        var acceptValue = true;
        var first = new AsyncActionCommand(() =>
        {
            firstCalls++;
            return completion.Task;
        });
        var toggleOption = new NotificationToggleOption(false, value =>
        {
            requestedValue = value;
            return acceptValue;
        })
        {
            Id = "test.preference",
            Label = "Synthetic preference"
        };
        var notification = new AppNotification
        {
            Id = "test.generic.notification",
            Message = "Synthetic independent notification",
            UiOptions = [toggleOption],
            UiActions =
            [
                new NotificationUiAction { Id = "test.first", Text = "First", Command = first },
                new NotificationUiAction
                {
                    Id = "test.second",
                    Text = "Second",
                    Command = new AsyncActionCommand(() =>
                    {
                        secondCalls++;
                        return Task.CompletedTask;
                    })
                }
            ]
        };
        try
        {
            notifications.Publish(notification);
            await Task.Delay(100);
            var actions = _window.FindControl<ItemsControl>("NotificationActions");
            var options = _window.FindControl<ItemsControl>("NotificationOptions");
            var buttons = actions.GetVisualDescendants().OfType<Button>().ToArray();
            var toggle = options.GetVisualDescendants().OfType<ToggleSwitch>().Single();
            check(buttons.Length == 2 && options.Bounds.Right <= actions.Bounds.Left,
                "Generic notification options precede multiple right-aligned command actions");

            buttons[0].Command.Execute(null);
            buttons[0].Command.Execute(null);
            buttons[1].Command.Execute(null);
            check(firstCalls == 1 && secondCalls == 1 && !first.CanExecute(null),
                "Notification actions invoke independent producer commands and suppress duplicate async execution");
            completion.SetResult();
            await Task.Delay(30);
            check(first.CanExecute(null), "Completing a notification action restores its availability");

            toggle.SetCurrentValue(ToggleSwitch.IsCheckedProperty, true);
            await Task.Delay(30);
            check(requestedValue && toggleOption.IsChecked && ReferenceEquals(notifications.GetCurrentNotification(), notification),
                "An accepted generic toggle applies its producer callback without dismissing the notification");
            acceptValue = false;
            toggle.SetCurrentValue(ToggleSwitch.IsCheckedProperty, false);
            await Task.Delay(30);
            check(!requestedValue && toggleOption.IsChecked && toggle.IsChecked == true,
                $"A rejected generic toggle restores the accepted displayed state (requested={requestedValue}, accepted={toggleOption.IsChecked}, displayed={toggle.IsChecked})");

            var failure = new AsyncActionCommand(() => throw new InvalidOperationException("Synthetic action failure"));
            try
            {
                await failure.ExecuteAsync();
            }
            catch (InvalidOperationException)
            {
                check(failure.CanExecute(null), "A failed notification command also restores its availability");
            }
        }
        finally
        {
            completion.TrySetResult();
            notifications.Dismiss(notification.Id);
        }
    }
}

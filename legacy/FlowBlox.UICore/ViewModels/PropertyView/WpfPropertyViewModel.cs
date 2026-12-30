using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Resolver;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.Views;

namespace FlowBlox.UICore.ViewModels.PropertyView;

/// <summary>
/// Keeps WPF controls and focus navigation outside the shared property transaction model.
/// </summary>
public class PropertyViewModel : PropertyViewModelBase
{
    public PropertyViewModel() : this(null)
    {
    }

    public PropertyViewModel(Window window) : base(
        parent => new PropertyControlResolver(window, parent),
        (tab, state) => FocusProperty(window, tab, state),
        fields => ShowUnusedFieldsAsync(window, fields))
    {
    }

    private static void FocusProperty(Window window, TabViewModel tab, PropertyControlViewModel state)
    {
        var editor = (FrameworkElement)state.Control;
        editor.Loaded += (_, _) =>
        {
            editor.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            var textBox = VisualTreeHelperExtensions.FindFirstChild<TextBox>(editor);
            if (textBox != null)
            {
                textBox.Focus();
                textBox.SelectAll();
            }
        };
        window?.Dispatcher.InvokeAsync(() =>
        {
            var tabs = VisualTreeHelperExtensions.FindChild<TabControl>(window);
            if (tabs != null)
                tabs.SelectedItem = tab;
        }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
    }

    public Task<bool> SaveAsync(Window window, bool withoutVerification = false) =>
        base.SaveAsync(withoutVerification);

    public Task<bool> ApplyAsync(Window window, bool withoutVerification = false) =>
        base.ApplyAsync(withoutVerification);

    private static Task<IReadOnlyList<FieldElement>> ShowUnusedFieldsAsync(Window owner, IEnumerable<FieldElement> fields)
    {
        var dialog = new UnusedRequiredFieldsWindow(fields) { Owner = owner };
        return Task.FromResult<IReadOnlyList<FieldElement>>(dialog.ShowDialog() == true ? dialog.GetSelectedFieldElements() : null);
    }

    public override void HandleClosing(object sender, CancelEventArgs args)
    {
        base.HandleClosing(sender, args);
        var window = sender as Window;
        if (window != null && window.DialogResult != true && CommitStatus != PropertyWindowCommitStatus.None)
            window.DialogResult = true;
    }
}

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Factory.PropertyView;

/// <summary>
/// Applies the shared icon style, asynchronous operation guard and message handling to generated actions.
/// </summary>
public sealed class PropertyOperationButton : Button
{
    protected override Type StyleKeyOverride => typeof(Button);
    private readonly PropertyEditorDescriptor _editor;
    private readonly Func<bool> _canExecute;

    public PropertyOperationButton(PropertyEditorDescriptor editor, string image, string tooltip, Func<Task> action, Func<bool> canExecute)
    {
        _editor = editor;
        _canExecute = canExecute;
        Name = "PropertyAction_" + image;
        Content = ActionImage.Create("FlowBlox.Image." + (image == "Create" ? "AddObject" : image));
        MinWidth = 28;
        MinHeight = 28;
        Padding = new Thickness(4);
        VerticalAlignment = VerticalAlignment.Top;
        ToolTip.SetTip(this, tooltip);
        Click += async (_, _) =>
        {
            if (!_canExecute() || !editor.TryBeginOperation())
                return;
            try
            {
                await action();
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Native property editor action failed.", exception);
                if (!editor.IsDisposed)
                {
                    var messages = FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>();
                    await messages.ShowMessageBoxAsync(exception.Message, PropertyViewTexts.Get("ResolveTabsFailed_Title"), FlowBloxMessageBoxTypes.Error);
                }
            }
            finally
            {
                editor.EndOperation();
            }
        };
        Refresh();
    }

    public void Refresh() => IsEnabled = !_editor.IsDisposed && !_editor.IsBusy && _canExecute();

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs args)
    {
        base.OnAttachedToVisualTree(args);
        _editor.OperationStateChanged += StateChanged;
        _editor.Value.ModelRefreshed += StateChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs args)
    {
        _editor.OperationStateChanged -= StateChanged;
        _editor.Value.ModelRefreshed -= StateChanged;
        base.OnDetachedFromVisualTree(args);
    }

    private void StateChanged(object? sender, EventArgs args) => Refresh();
}

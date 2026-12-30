using FlowBlox.AvaloniaDesktop.Resources;
#nullable enable annotations
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Avalonia.Views;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using System.Threading.Tasks;
using System;


namespace FlowBlox.AppWindow.Contents
{
    public class FieldView : NativePanel
    {
        private readonly FieldViewControl _fieldViewControl;
        private readonly FieldViewModel? _viewModel;

        public FieldView()
        {
            Text = FlowBloxResourceUtil.GetLocalizedString("FieldView_Text", typeof(FlowBloxMainUITexts));
            Name = Text;

            _fieldViewControl = new FieldViewControl(CopyTextAsync,
                field => FlowBlox.UICore.Shared.Utilities.DesktopFileEditor.OpenUsingEditor(field.StringValue, field.FullyQualifiedName),
                Dispatch);
            Content = _fieldViewControl;



            _viewModel = _fieldViewControl.DataContext as FieldViewModel;
        }

        internal void AfterProjectFullyInitialized()
        {
            _viewModel?.AfterProjectFullyInitialized();
        }

        private Task CopyTextAsync(string text)
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard
                ?? throw new InvalidOperationException("The field panel is not attached to a desktop clipboard.");
            return clipboard.SetTextAsync(text);
        }
    }
}

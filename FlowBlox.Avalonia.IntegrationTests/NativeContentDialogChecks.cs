using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using AvaloniaEdit;
using FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeContentEditorsAsync(Action<bool, string> check, string directory)
    {
        var dialog = new EditContentView("{\"value\":1}");
        var completion = dialog.ShowDialog<bool>(_window);
        try
        {
            await WaitNativePropertyAsync(() => dialog.GetVisualDescendants().OfType<TextEditor>().Any(editor => editor.Bounds.Height > 0));
            var editor = dialog.GetVisualDescendants().OfType<TextEditor>().Single();
            var syntax = dialog.GetVisualDescendants().OfType<ComboBox>().Single(control => control.Name == "SyntaxSelector");
            syntax.SelectedItem = syntax.ItemsSource.Cast<string>().Single(name => string.Equals(name, "JSON", StringComparison.OrdinalIgnoreCase));
            var format = dialog.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "FormatButton");
            await WaitNativePropertyAsync(() => format.IsEffectivelyVisible && format.IsEffectivelyEnabled);
            InvokeOptionsButton(format);
            check(dialog.ContentText.Contains(Environment.NewLine, StringComparison.Ordinal) && editor.Text == dialog.ContentText,
                "Native content formatting updates the shared draft and visible AvaloniaEdit document together");
            editor.Document.Insert(editor.Document.TextLength, " ");
            check(dialog.ContentText.EndsWith(" ", StringComparison.Ordinal),
                "Editing the native content document updates its shared draft through the original notification pipeline");
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-content-editor.png"));
            InvokeOptionsButton(dialog.FindControl<Button>("BackButton"));
            check(!await completion, "Native content Back returns cancellation after editing and formatting its draft");
        }
        finally
        {
            if (dialog.IsVisible)
                dialog.Close(false);
        }

        var inspection = new DisplayContentView("{\"value\":1}");
        try
        {
            inspection.Show(_window);
            await WaitNativePropertyAsync(() => inspection.GetVisualDescendants().OfType<TextEditor>().Any(editor => editor.Bounds.Height > 0));
            var editor = inspection.GetVisualDescendants().OfType<TextEditor>().Single();
            check(editor.IsReadOnly && !inspection.FindControl<Button>("SaveButton").IsVisible
                  && inspection.GetVisualDescendants().OfType<Button>().Where(button => button.Name is "ImportTextButton" or "ImportBytesButton").All(button => !button.IsVisible),
                "Native content inspection disables input and import while retaining the shared viewing surface");
        }
        finally
        {
            inspection.Close(false);
        }
    }
}

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.VisualTree;
using FlowBlox.UICore.Avalonia.Factory.PropertyView;
using FlowBlox.UICore.Avalonia.ViewModels.PropertyView;
using FlowBlox.UICore.Shared.Interfaces;
using NativeProperties = FlowBlox.UICore.Avalonia.Views.PropertyView;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativePropertyCodeAsync(Action<bool, string> check, string directory)
    {
        var target = new NativePropertyCodeSettings();
        target.OnAfterLoad();
        using var model = new PropertyViewModel();
        model.Open(target, deepCopy: false);
        var view = new NativeProperties { DataContext = model };
        var dialog = new Window { Width = 740, Height = 480, Content = view, ShowInTaskbar = false };
        try
        {
            dialog.Show(_window);
            await WaitNativePropertyAsync(() => view.GetVisualDescendants().OfType<AvaloniaEditTextBoxFactory>().Any(editor => editor.Bounds.Width > 0));
            var editor = view.GetVisualDescendants().OfType<AvaloniaEditTextBoxFactory>().Single();
            check(editor.SyntaxHighlighting?.Name == "SQL" && editor.Text == target.Code && !model.IsDirty,
                "Native generated code editor loads the original SQL XSHD without an initial model write");
            var writes = 0;
            target.PropertyChanged += (_, args) => { if (args.PropertyName == nameof(target.Code)) writes++; };
            var insertion = (IPropertyTextEditor)editor;
            insertion.SelectionStart = 7;
            insertion.SelectionLength = 1;
            FlowBlox.UICore.Utilities.TextBoxHelper.ApplyFieldDefinitionsToTextBox(new[] { "$User::Counter" }, insertion);
            check(target.RawCode == "select $User::Counter;" && writes == 1 && model.IsDirty,
                "Native code insertion replaces the selected text with one successful model commit");
            editor.Undo();
            check(target.RawCode == "select 1;", "Native code insertion retains one-step undo through the document update pipeline");
            model.IsDirty = false;
            target.Language = "FlowBlox.UICore.Resources.Highlighting.JQL.xshd";
            target.Publish(nameof(target.Language));
            check(editor.SyntaxHighlighting?.Name == "JQL" && target.RawCode == "select 1;" && !model.IsDirty,
                "Changing the configured language loads the original JQL XSHD while preserving text and clean state");
            editor.Document.Remove(0, editor.Document.TextLength);
            await WaitNativePropertyAsync(() => editor.Text == target.Fallback);
            check(target.RawCode == string.Empty && model.IsDirty,
                "A native code fallback refresh waits for document completion without rewriting the configured empty value");
            editor.Undo();
            check(target.RawCode == "select 1;", "Undo after fallback presentation restores the previous configured code without a reentrant update");
            var longText = string.Join(" ", Enumerable.Repeat("select field from table", 30));
            editor.Document.Replace(0, editor.Document.TextLength, longText);
            editor.WordWrap = true;
            dialog.UpdateLayout();
            await Task.Delay(60);
            editor.TextArea.TextView.EnsureVisualLines();
            check(editor.TextArea.TextView.VisualLines.Sum(line => line.TextLines.Count) > editor.Document.LineCount
                && target.RawCode == longText && editor.Document.LineCount == 1,
                "Native code wrapping creates visual continuations while preserving the original single configured line");
            target.Multiline = false;
            target.Publish(nameof(target.Multiline));
            check(!editor.ShowLineNumbers, "The native code editor updates its single-line presentation from the existing multiline member");
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-property-code.png"));
        }
        finally
        {
            dialog.Close();
        }
    }
}

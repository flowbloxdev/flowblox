using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.UICore.ViewModels.FieldSelection;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeInputFilesAsync(Action<bool, string> check, string directory)
    {
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsInputDir);
        var previousDirectory = option.PersistentValue;
        option.PersistentValue = Path.Combine(directory, "input-file-workflow");
        var project = new FlowBloxProject { ProjectName = "SyntheticInputFiles" };
        var dialog = new Native.ManageInputFilesWindow(project);
        try
        {
            dialog.Show(_window);
            var model = dialog.ViewModel;
            InvokeOptionsButton(dialog.FindControl<Button>("CreateButton"));
            var file = model.SelectedInputFile;
            file.RelativePath = "names.csv";
            file.ContentBytes = Encoding.UTF8.GetBytes("Name\nAda\nGrace");
            var grid = dialog.FindControl<DataGrid>("InputFilesGrid");
            grid.SelectedItem = file;
            grid.CurrentColumn = grid.Columns[6];
            grid.BeginEdit();
            await Task.Delay(50);
            var editor = grid.GetVisualDescendants().OfType<TextBox>().Single(text => ReferenceEquals(text.DataContext, file) && text.IsEffectivelyVisible);
            editor.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = global::Avalonia.Input.InputElement.KeyDownEvent,
                Key = Key.F,
                KeyModifiers = KeyModifiers.Control
            });
            var picker = await WaitNativeOwnedAsync<Native.FieldSelectionWindow>(dialog);
            var modes = picker.FindControl<TabControl>("Modes");
            var choices = (DataGrid)modes.Items.Cast<TabItem>().Single().Content;
            choices.SelectedItem = choices.ItemsSource.Cast<InputFileRowViewModel>().Single(row => row.Key == "Path");
            InvokeOptionsButton(picker.FindControl<Button>("ConfirmButton"));
            await WaitNativePropertyAsync(() => file.Command.Contains("$InputFile::Path"));
            check(ReferenceEquals(project.InputFiles.Single(), file) && editor.Text.Contains("$InputFile::Path"),
                "Native input-file creation updates the project immediately and Ctrl+F inserts a selected input-file placeholder into its command cell");
            grid.CommitEdit(DataGridEditingUnit.Cell, true);
            file.Command = OperatingSystem.IsWindows()
                ? "type \"$InputFile::Path\" > \"copied names.txt\""
                : "cat \"$InputFile::Path\" > \"copied names.txt\"";
            InvokeOptionsButton(dialog.FindControl<Button>("ExecuteButton"));
            var message = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(dialog);
            await WaitNativePropertyAsync(() => !model.IsBusy);
            check(File.ReadAllText(Path.Combine(project.ProjectInputDirectory, "copied names.txt")) == "Name\nAda\nGrace" &&
                  model.ExecuteInputFileCommandCommand.CanExecute(null),
                "Native input-file execution materializes its template, resolves the path through the existing shell executor and restores mutation commands after completion");
            ClickOptionsButton(message, "AcceptButton");
            InvokeOptionsButton(dialog.FindControl<Button>("CreateButton"));
            var second = model.SelectedInputFile;
            grid.SelectedItems.Clear();
            grid.SelectedItems.Add(file);
            grid.SelectedItems.Add(second);
            InvokeOptionsButton(dialog.FindControl<Button>("RemoveButton"));
            check(project.InputFiles.Count == 0 && File.Exists(Path.Combine(project.ProjectInputDirectory, "names.csv")),
                "Native input-file multi-delete removes every selected managed entry while preserving materialized user files");
            dialog.UpdateLayout();
            SaveNativeOptionsImage(dialog, Path.Combine(directory, "native-input-files.png"));
        }
        finally
        {
            dialog.Close(false);
            option.PersistentValue = previousDirectory;
        }

        var protectedFile = new FlowBloxInputFile { RelativePath = "readonly.csv" };
        project.InputFiles.Add(protectedFile);
        var readOnly = new Native.ManageInputFilesWindow(project, readOnly: true);
        try
        {
            readOnly.Show(_window);
            readOnly.ViewModel.SelectedInputFile = protectedFile;
            readOnly.ViewModel.CreateInputFileCommand.Execute(null);
            readOnly.ViewModel.RemoveInputFileCommand.Execute(null);
            check(readOnly.FindControl<DataGrid>("InputFilesGrid").IsReadOnly && project.InputFiles.Count == 1 &&
                  !readOnly.ViewModel.UploadInputFileCommand.CanExecute(null) && !readOnly.ViewModel.ExecuteInputFileCommandCommand.CanExecute(null) &&
                  readOnly.ViewModel.DownloadInputFileCommand.CanExecute(null),
                "Native input-file read-only mode rejects mutation and execution while retaining export and inspection");
        }
        finally
        {
            readOnly.Close(false);
        }
    }
}

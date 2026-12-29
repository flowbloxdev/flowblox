using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckManageInputFilesRemovalAsync(Action<bool, string> check)
    {
        var first = new FlowBloxInputFile { RelativePath = "first.txt" };
        var retained = new FlowBloxInputFile { RelativePath = "retained.txt" };
        var last = new FlowBloxInputFile { RelativePath = "last.txt" };
        var project = new FlowBloxProject
        {
            InputFiles = [first, retained, last]
        };
        var dialog = new ManageInputFilesWindow(project)
        {
            ShowInTaskbar = false
        };

        try
        {
            dialog.Show();
            await Task.Delay(150);
            dialog.UpdateLayout();

            var viewModel = (ManageInputFilesViewModel)dialog.DataContext;
            var grid = (DataGrid)dialog.FindName("InputFilesGrid");
            var iconHeaders = MenuVisuals<DataGridColumnHeader>(grid)
                .Where(header => header.Column?.HeaderTemplate != null)
                .OrderBy(header => header.Column.DisplayIndex)
                .ToArray();
            check(iconHeaders.Length == 3 && iconHeaders.All(header =>
                    header.ToolTip is string text && text == (string)header.Column.Header && text.Any(char.IsLower)),
                "All input file icon headers expose the original localized tooltip across the header");
            check(iconHeaders[0].Column is DataGridTemplateColumn &&
                  iconHeaders.Skip(1).All(header => header.Column is DataGridCheckBoxColumn) &&
                  iconHeaders[2].Column.DisplayIndex == grid.Columns.Count - 1,
                "The two checkbox columns follow sync mode at the right edge");

            grid.SelectedItems.Add(first);
            grid.SelectedItems.Add(last);
            var removeButton = MenuVisuals<Button>(dialog)
                .Single(button => ReferenceEquals(button.Command, viewModel.RemoveInputFileCommand));

            check(removeButton.Command.CanExecute(removeButton.CommandParameter),
                "Input file removal is enabled for a multiple selection");
            removeButton.Command.Execute(removeButton.CommandParameter);

            check(viewModel.InputFiles.SequenceEqual(new[] { retained })
                && project.InputFiles.SequenceEqual(new[] { retained })
                && grid.SelectedItems.Count == 0,
                "Input file removal deletes every selected entry from the grid and project while retaining unselected files");

            var readOnlyViewModel = new ManageInputFilesViewModel(null, project, isReadOnly: true)
            {
                SelectedInputFile = retained
            };
            readOnlyViewModel.RemoveInputFileCommand.Execute(new[] { retained });
            check(readOnlyViewModel.InputFiles.SequenceEqual(new[] { retained })
                && project.InputFiles.SequenceEqual(new[] { retained }),
                "Read-only input file management rejects removal even when the command is invoked directly");
        }
        finally
        {
            dialog.Close();
        }
    }
}

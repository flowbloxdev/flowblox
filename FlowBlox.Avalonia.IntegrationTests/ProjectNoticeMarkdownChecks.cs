using System;
using System.IO;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Documents;
using FlowBlox.AvaloniaDesktop.Interop.Wpf;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Models.Project.Launcher;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private void CheckProjectNoticeMarkdown(Action<bool, string> check, string directory)
    {
        foreach (var markdown in new[] { true, false })
        {
            var project = new FlowBloxProject
            {
                ProjectName = "Notice rendering",
                EnableSessions = markdown,
                Notice = markdown
                    ? "## Setup\n\nRead the [setup guide](https://example.com/guide).\n\n- First input\n- Second input"
                    : "Plain project notes\n\nKeep this line readable."
            };
            var shortcut = new ProjectShortcut { Name = project.ProjectName, ProjectFile = Path.Combine(directory, "notice.fbprj") };
            var dialog = new ProjectExecutionWindow(shortcut, project);
            ((Expander)dialog.FindName("ProjectNoticeExpander")).IsExpanded = true;
            Exception failure = null;
            dialog.ContentRendered += (_, _) =>
            {
                try
                {
                    var sessionHint = (Border)dialog.FindName("SessionHint");
                    check(sessionHint.IsVisible == project.EnableSessions && sessionHint.CornerRadius.TopLeft > 0,
                        "Run Project uses a rounded information banner only when sessions are enabled");
                    var viewer = FindLauncherVisuals<FlowDocumentScrollViewer>(dialog).Single();
                    var document = viewer.Document;
                    var text = new TextRange(document.ContentStart, document.ContentEnd).Text;
                    if (markdown)
                    {
                        check(document.Blocks.OfType<Paragraph>().Any(paragraph => paragraph.FontSize > document.FontSize
                                && new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text.Trim() == "Setup"),
                            "Run Project renders Markdown section headings");
                        check(document.Blocks.OfType<Paragraph>().SelectMany(paragraph => paragraph.Inlines.OfType<Hyperlink>())
                                .Any(link => (link.NavigateUri?.AbsoluteUri ?? link.CommandParameter?.ToString()) == "https://example.com/guide"),
                            "Run Project renders labeled Markdown hyperlinks");
                        check(document.Blocks.OfType<System.Windows.Documents.List>().Any(),
                            "Run Project renders Markdown lists");
                    }
                    else
                    {
                        check(text.Contains("Plain project notes", StringComparison.Ordinal)
                                && text.Contains("Keep this line readable.", StringComparison.Ordinal),
                            "Run Project keeps unformatted project notes readable");
                    }
                    CaptureProjectCards(dialog, Path.Combine(directory, markdown ? "run-project-markdown.png" : "run-project-plain-text.png"));
                }
                catch (Exception exception) { failure = exception; }
                finally { dialog.Close(); }
            };
            WpfDialogHost.ShowDialog(dialog, _window);
            if (failure != null)
                throw failure;
        }

        CheckReadOnlyContentMarkdown(check);
    }

    private void CheckReadOnlyContentMarkdown(Action<bool, string> check)
    {
        const string markdown = "## Answer\n\n- First item\n- Second item";
        var dialog = new DisplayContentView(markdown);
        Exception failure = null;
        dialog.ContentRendered += (_, _) =>
        {
            try
            {
                var viewer = FindLauncherVisuals<FlowDocumentScrollViewer>(dialog).Single();
                var model = (DisplayContentViewModel)dialog.DataContext;
                check(model.IsReadOnly && model.ShowTextEditor && !viewer.IsVisible,
                    "Field content opens as read-only text");

                model.ShowMarkdownPreview = true;
                dialog.UpdateLayout();
                check(viewer.IsVisible && viewer.Document.Blocks.OfType<System.Windows.Documents.List>().Any(),
                    "Field content renders Markdown lists on demand");

                model.ShowMarkdownPreview = false;
                check(model.ContentText == markdown && model.ShowTextEditor,
                    "Switching back to text preserves the exact field value");
            }
            catch (Exception exception) { failure = exception; }
            finally { dialog.Close(); }
        };
        WpfDialogHost.ShowDialog(dialog, _window);
        if (failure != null)
            throw failure;
    }
}

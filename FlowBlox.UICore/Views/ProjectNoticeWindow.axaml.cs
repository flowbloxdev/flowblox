using System.Diagnostics;
using Avalonia.Controls;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Projects;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class ProjectNoticeWindow : Window
{
    public ProjectNoticeWindow(FlowBloxProject project)
    {
        InitializeComponent();
        ProjectDescription.Description = string.Format(ProjectNoticeTexts.Get("Description"), project.ProjectName);
        NoticeMarkdown.Engine = new Markdown.Avalonia.Markdown { HyperlinkCommand = new RelayCommand(OpenLink) };
        NoticeMarkdown.Markdown = project.Notice ?? string.Empty;
        ContinueButton.Click += (_, _) =>
        {
            if (ReadNotice.IsChecked == true)
            {
                var options = FlowBloxOptions.GetOptionInstance();
                var option = options.GetOption(OptionsConstants.ProjectsReadNotices);
                option.PersistentValue = ProjectNoticeReadState.MarkRead(project, option.PersistentValue);
                options.Save();
            }
            Close(true);
        };
    }

    private static void OpenLink(object parameter)
    {
        if (!Uri.TryCreate(parameter?.ToString(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            return;
        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("Failed to open a project notice hyperlink.", exception);
        }
    }
}

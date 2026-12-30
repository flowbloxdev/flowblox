using FlowBlox.Core.Models.Project;
using ICSharpCode.AvalonEdit.Document;

namespace FlowBlox.UICore.ViewModels;

/// <summary>
/// Keeps the retained WPF editor documents outside the shared project form model.
/// </summary>
public sealed class WpfCreateEditProjectViewModel : CreateEditProjectViewModel
{
    public WpfCreateEditProjectViewModel(FlowBloxProject project, bool isEditing, Action<bool> close)
        : base(project, isEditing, close)
    {
        DescriptionDocument.Text = Description;
        NoticeDocument.Text = Notice;
        DescriptionDocument.TextChanged += (_, _) => Description = DescriptionDocument.Text;
        NoticeDocument.TextChanged += (_, _) => Notice = NoticeDocument.Text;
    }

    public TextDocument DescriptionDocument { get; } = new();
    public TextDocument NoticeDocument { get; } = new();
}

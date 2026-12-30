using System.IO;
using System.Windows;
using ICSharpCode.AvalonEdit.Document;
using ICSharpCode.AvalonEdit.Highlighting;
using Microsoft.Win32;

namespace FlowBlox.UICore.ViewModels;

/// <summary>
/// Retains WPF document, clipboard and file dialogs around the shared content model.
/// </summary>
public class InnerContentViewModel : InnerContentViewModelBase
{
    private readonly TextDocument _document = new();

    public InnerContentViewModel() : base(HighlightingManager.Instance.HighlightingDefinitions.Select(definition => definition.Name))
    {
        _document.TextChanged += (_, _) => NotifyContentChanged();
    }

    public TextDocument Document => _document;
    protected override string DocumentText { get => _document.Text; set => _document.Text = value; }
    public IHighlightingDefinition? SelectedHighlightingDefinition =>
        SelectedContentType == DefaultContentType ? null : HighlightingManager.Instance.GetDefinition(SelectedContentType);

    protected override void ReportFormattingError() => MessageBox.Show(
        Resources.EditContentView.Error_DocumentFormatting,
        Resources.EditContentView.Error_InvalidContent_Title,
        MessageBoxButton.OK,
        MessageBoxImage.Warning);

        protected override void Copy() => Clipboard.SetText(ContentText);

        protected override void ImportTextFromFile()
        {
            if (!CanEdit)
                return;

            var dialog = new OpenFileDialog { Title = "Open File", Filter = "All Files (*.*)|*.*" };
            if (dialog.ShowDialog() != true)
                return;

            ContentText = File.ReadAllText(dialog.FileName);
            SelectedContentType = GuessContentTypeFromExtension(Path.GetExtension(dialog.FileName));
        }

        protected override void ImportBytesFromFile()
        {
            if (!CanEdit)
                return;

            var dialog = new OpenFileDialog { Title = "Open binary file", Filter = "All files (*.*)|*.*" };
            if (dialog.ShowDialog() != true)
                return;

            ContentText = Convert.ToBase64String(File.ReadAllBytes(dialog.FileName));
            SelectedContentType = DefaultContentType;
        }

        protected override void ExportTextToFile()
        {
            var dialog = new SaveFileDialog
            {
                Title = "Save text",
                Filter = "Text files (*.txt)|*.txt|All files (*.*)|*.*"
            };
            if (dialog.ShowDialog() == true)
                File.WriteAllText(dialog.FileName, ContentText);
        }

        protected override void ExportBase64ToFile()
        {
            var buffer = new byte[ContentText.Length];
            if (!Convert.TryFromBase64String(ContentText, buffer, out var bytesWritten))
            {
                ShowInvalidBase64Message();
                return;
            }

            var dialog = new SaveFileDialog
            {
                Title = "Save decoded Base64 content",
                Filter = "All files (*.*)|*.*"
            };
            if (dialog.ShowDialog() == true)
                File.WriteAllBytes(dialog.FileName, buffer.AsSpan(0, bytesWritten));
        }

        private static void ShowInvalidBase64Message() => MessageBox.Show(
            Resources.EditContentView.Error_InvalidBase64,
            Resources.EditContentView.Error_InvalidContent_Title,
            MessageBoxButton.OK,
            MessageBoxImage.Warning);

}

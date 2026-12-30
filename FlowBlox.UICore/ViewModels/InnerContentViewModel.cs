using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Windows.Input;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Formatting;

namespace FlowBlox.UICore.ViewModels
{

    public abstract class InnerContentViewModelBase : INotifyPropertyChanged
    {
        public const string DefaultContentType = "TEXT";
        private const string JsonContentType = "JSON";
        private static readonly Regex Base64CharactersRegex = new(
            @"\A[\r\n\t ]*[A-Za-z0-9+/][A-Za-z0-9+/\r\n\t ]*={0,2}[\r\n\t ]*\z",
            RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);

        protected abstract string DocumentText { get; set; }
        private string _selectedContentType = DefaultContentType;
        private bool _isReadOnly;
        private bool _enableFieldSelection;

        protected InnerContentViewModelBase(IEnumerable<string> highlightingNames)
        {
            AvailableContentTypes = [DefaultContentType, .. highlightingNames.OrderBy(name => name)];

            CopyCommand = new RelayCommand(Copy);
            ImportTextFromFileCommand = new RelayCommand(ImportTextFromFile, () => CanEdit);
            ImportBytesFromFileCommand = new RelayCommand(ImportBytesFromFile, () => CanEdit);
            ExportTextToFileCommand = new RelayCommand(ExportTextToFile);
            ExportBase64ToFileCommand = new RelayCommand(ExportBase64ToFile, () => IsPotentialBase64Content);
            FormatDocumentCommand = new RelayCommand(FormatDocument);
            FormattingProvider = GetFormattingProvider(SelectedContentType);
        }

        public ObservableCollection<string> AvailableContentTypes { get; }

        public string ContentText
        {
            get => DocumentText;
            set
            {
                var normalized = value ?? string.Empty;
                if (DocumentText == normalized)
                    return;

                DocumentText = normalized;
                OnPropertyChanged("Document");
            }
        }

        public bool IsReadOnly
        {
            get => _isReadOnly;
            set
            {
                if (_isReadOnly == value)
                    return;

                _isReadOnly = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanEdit));
                OnPropertyChanged(nameof(ShowFieldPlaceholderButton));
                InvalidateCommands();
            }
        }

        public bool EnableFieldSelection
        {
            get => _enableFieldSelection;
            set
            {
                if (_enableFieldSelection == value)
                    return;

                _enableFieldSelection = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ShowFieldPlaceholderButton));
            }
        }

        public bool CanEdit => !IsReadOnly;
        public bool ShowFieldPlaceholderButton => EnableFieldSelection && CanEdit;
        public bool IsPotentialBase64Content => Base64CharactersRegex.IsMatch(ContentText);

        public string SelectedContentType
        {
            get => _selectedContentType;
            set
            {
                var normalized = string.IsNullOrWhiteSpace(value) ? DefaultContentType : value;
                if (string.Equals(_selectedContentType, normalized, StringComparison.Ordinal))
                    return;

                _selectedContentType = normalized;
                FormattingProvider = GetFormattingProvider(normalized);
                OnPropertyChanged();
                OnPropertyChanged("SelectedHighlightingDefinition");
                OnPropertyChanged(nameof(FormattingProvider));
                OnPropertyChanged(nameof(CanFormatDocument));
            }
        }

        public IContentFormattingProvider? FormattingProvider { get; private set; }
        public bool CanFormatDocument => FormattingProvider != null;

        public ICommand CopyCommand { get; }
        public ICommand ImportTextFromFileCommand { get; }
        public ICommand ImportBytesFromFileCommand { get; }
        public ICommand ExportTextToFileCommand { get; }
        public ICommand ExportBase64ToFileCommand { get; }
        public ICommand FormatDocumentCommand { get; }

        protected abstract void Copy();
        protected abstract void ImportTextFromFile();
        protected abstract void ImportBytesFromFile();
        protected abstract void ExportTextToFile();
        protected abstract void ExportBase64ToFile();
        protected abstract void ReportFormattingError();

        private void FormatDocument()
        {
            var provider = FormattingProvider;
            if (provider == null)
                return;

            try
            {
                ContentText = provider.Format(ContentText);
            }
            catch (FormatException)
            {
                ReportFormattingError();
            }
        }

        private static IContentFormattingProvider? GetFormattingProvider(string? contentType) =>
            ContentFormattingProviderFactory.GetFormattingProvider(contentType);

        protected string GuessContentTypeFromExtension(string? extension)
        {
            var contentType = extension?.TrimStart('.').ToLowerInvariant() switch
            {
                "json" => JsonContentType,
                "xml" or "xaml" => "XML",
                "cs" => "C#",
                "js" or "ts" => "JavaScript",
                "sql" => "SQL",
                "html" or "htm" => "HTML",
                "yaml" or "yml" => "XML",
                _ => DefaultContentType
            };
            return AvailableContentTypes.Contains(contentType) 
                ? contentType 
                : DefaultContentType;
        }

        protected void NotifyContentChanged()
        {
            OnPropertyChanged(nameof(ContentText));
            OnPropertyChanged(nameof(IsPotentialBase64Content));
            InvalidateCommands();
        }

        private void InvalidateCommands()
        {
            foreach (var command in new[] { CopyCommand, ImportTextFromFileCommand, ImportBytesFromFileCommand, ExportTextToFileCommand, ExportBase64ToFileCommand, FormatDocumentCommand })
                (command as RelayCommand)?.Invalidate();
        }

        public event PropertyChangedEventHandler? PropertyChanged;

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

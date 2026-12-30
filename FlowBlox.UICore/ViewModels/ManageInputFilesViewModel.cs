using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Models;
using Texts = FlowBlox.UICore.Shared.Resources.InputFilesTexts;
using FlowBlox.UICore.Utilities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace FlowBlox.UICore.ViewModels
{
    public abstract class ManageInputFilesViewModelBase : INotifyPropertyChanged, IDisposable
    {
        private const string DefaultInputFileNamePrefix = "new-file";
        private const string DefaultInputFileName = DefaultInputFileNamePrefix + ".txt";

        private readonly FlowBloxProject _project;
        private readonly bool _isReadOnly;
        private bool _isBusy;

        private FlowBloxInputFile _selectedInputFile;

        public RelayCommand CloseCommand { get; }
        public RelayCommand OpenInputDirectoryCommand { get; }

        public RelayCommand CreateInputFileCommand { get; }
        public RelayCommand UploadInputFileCommand { get; }
        public RelayCommand InheritInputFileCommand { get; }
        public RelayCommand DownloadInputFileCommand { get; }
        public RelayCommand OpenInputFileInExplorerCommand { get; }
        public RelayCommand RemoveInputFileCommand { get; }
        public RelayCommand ExecuteInputFileCommandCommand { get; }

        public ObservableCollection<FlowBloxInputFile> InputFiles { get; }
        public ObservableCollection<FlowBloxInputFileSyncMode> SyncModes { get; }

        public string ProjectInputDirectory => _project?.ProjectInputDirectory ?? "";
        public bool IsReadOnly => _isReadOnly || _isBusy;
        public bool IsBusy => _isBusy;

        public FlowBloxInputFile SelectedInputFile
        {
            get => _selectedInputFile;
            set
            {
                if (ReferenceEquals(_selectedInputFile, value))
                    return;

                _selectedInputFile = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsInputFileSelected));
                InvalidateCommands();
            }
        }

        public bool HasInheritedInputFiles => InputFiles.Any(file => file.IsInherited);

        public bool IsInputFileSelected => SelectedInputFile != null;

        protected ManageInputFilesViewModelBase(FlowBloxProject project, bool isReadOnly = false)
        {
            _project = project;
            _isReadOnly = isReadOnly;

            InputFiles = new ObservableCollection<FlowBloxInputFile>(_project?.InputFiles ?? new System.Collections.Generic.List<FlowBloxInputFile>());
            foreach (var inputFile in InputFiles)
                inputFile.PropertyChanged += InputFilePropertyChanged;
            InputFiles.CollectionChanged += (_, args) =>
            {
                foreach (var file in args.OldItems?.OfType<FlowBloxInputFile>() ?? [])
                    file.PropertyChanged -= InputFilePropertyChanged;
                foreach (var file in args.NewItems?.OfType<FlowBloxInputFile>() ?? [])
                    file.PropertyChanged += InputFilePropertyChanged;
                OnPropertyChanged(nameof(HasInheritedInputFiles));
            };
            SyncModes = new ObservableCollection<FlowBloxInputFileSyncMode>(
                Enum.GetValues(typeof(FlowBloxInputFileSyncMode)).Cast<FlowBloxInputFileSyncMode>());

            CloseCommand = new RelayCommand(RequestClose, () => !IsBusy);

            OpenInputDirectoryCommand = new RelayCommand(OpenInputDirectory);

            CreateInputFileCommand = new RelayCommand(CreateInputFile, () => !IsReadOnly);
            InheritInputFileCommand = new RelayCommand(InheritInputFile, () => !IsReadOnly);
            UploadInputFileCommand = new RelayCommand(UploadInputFile, () => IsInputFileSelected && !IsReadOnly);
            DownloadInputFileCommand = new RelayCommand(DownloadInputFile, () => IsInputFileSelected);
            OpenInputFileInExplorerCommand = new RelayCommand(OpenInputFileInExplorer, () => IsInputFileSelected);
            RemoveInputFileCommand = new RelayCommand(RemoveInputFiles, _ => IsInputFileSelected && !IsReadOnly);
            ExecuteInputFileCommandCommand = new RelayCommand(ExecuteSelectedInputFileCommand, () => IsInputFileSelected && !IsReadOnly);
        }

        private void InputFilePropertyChanged(object sender, PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(FlowBloxInputFile.IsInherited))
                OnPropertyChanged(nameof(HasInheritedInputFiles));
        }

        private void OpenInputDirectory()
        {
            try
            {
                var dir = FlowBloxInputFileHelper.PrepareInputDirectory(_project);
                if (string.IsNullOrWhiteSpace(dir))
                    return;

                OpenDirectory(dir);
            }
            catch (Exception ex)
            {
                InputDirectoryErrorReporter.Show(ex, ProjectInputDirectory);
            }
        }

        private void CreateInputFile()
        {
            if (_project == null || IsReadOnly)
                return;

            var tpl = new FlowBloxInputFile
            {
                RelativePath = DefaultInputFileName,
                ContentBase64 = "",
                Command = "",
                ExecuteBeforeRuntime = false
            };

            InputFiles.Add(tpl);

            // Keep project list in sync (no explicit save button needed).
            _project.InputFiles ??= new System.Collections.Generic.List<FlowBloxInputFile>();
            _project.InputFiles.Add(tpl);

            SelectedInputFile = tpl;
        }

        private async void InheritInputFile()
        {
            if (_project == null || IsReadOnly)
                return;

            try
            {
                var sources = FlowBloxInputFileInheritance.GetSources(_project);
                if (sources.Count == 0)
                {
                    ShowNotification(FlowBloxResourceUtil.GetLocalizedString("Message_NoInheritanceSources", typeof(Texts)));
                    return;
                }

                var source = await SelectInheritanceSourceAsync(sources);
                if (source == null)
                    return;

                var target = SelectedInputFile;
                var created = target == null;
                target ??= new FlowBloxInputFile();
                FlowBloxInputFileInheritance.Inherit(_project, target, source.ExecuteProject, source.InputFile.RelativePath);
                if (string.IsNullOrWhiteSpace(target.FileName)
                    || target.FileName.StartsWith(DefaultInputFileNamePrefix, StringComparison.OrdinalIgnoreCase))
                    target.RelativePath = source.InputFile.FileName;
                if (created)
                {
                    _project.InputFiles ??= [];
                    _project.InputFiles.Add(target);
                    InputFiles.Add(target);
                }
                SelectedInputFile = target;
            }
            catch (Exception ex)
            {
                FlowBlox.Core.Logging.FlowBloxLogManager.Instance.GetLogger().Error("Failed to inherit a managed input file.", ex);
                ShowError(FlowBloxResourceUtil.GetLocalizedString("Error_InheritInputFileFailed", typeof(Texts)), ex.Message);
            }
        }

        private async void UploadInputFile()
        {
            if (SelectedInputFile == null || IsReadOnly)
                return;

            try
            {
                var upload = await ReadUploadAsync();
                if (upload == null)
                    return;
                SelectedInputFile.ContentBytes = upload.Content;

                // Replace an empty or automatically generated file name with the uploaded file name.
                if (string.IsNullOrWhiteSpace(SelectedInputFile.FileName)
                    || SelectedInputFile.FileName.StartsWith(DefaultInputFileNamePrefix, StringComparison.OrdinalIgnoreCase))
                    SelectedInputFile.RelativePath = upload.FileName;

                OnPropertyChanged(nameof(InputFiles));
                OnPropertyChanged(nameof(SelectedInputFile));
            }
            catch (Exception ex)
            {
                ShowError(FlowBloxResourceUtil.GetLocalizedString("Error_UploadTemplateFailed", typeof(Texts)), ex.Message);
            }
        }

        private async void DownloadInputFile()
        {
            if (SelectedInputFile == null)
                return;

            var defaultName = !string.IsNullOrWhiteSpace(SelectedInputFile.FileName) ? SelectedInputFile.FileName : "input-file.bin";

            try
            {
                var bytes = SelectedInputFile.ContentBytes ?? Array.Empty<byte>();
                if (!await WriteDownloadAsync(defaultName, bytes))
                    return;

                ShowNotification(FlowBloxResourceUtil.GetLocalizedString("Message_TemplateDownloaded", typeof(Texts)));
            }
            catch (Exception ex)
            {
                ShowError(FlowBloxResourceUtil.GetLocalizedString("Error_DownloadTemplateFailed", typeof(Texts)), ex.Message);
            }
        }

        private void OpenInputFileInExplorer()
        {
            if (SelectedInputFile == null)
                return;

            try
            {
                var inputDir = ProjectInputDirectory;
                if (string.IsNullOrWhiteSpace(inputDir))
                    return;

                var targetPath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(inputDir, SelectedInputFile.RelativePath);

                if (!File.Exists(targetPath))
                {
                    ShowError(
                        FlowBloxResourceUtil.GetLocalizedString("Error_TemplateFileMissing", typeof(Texts)),
                        targetPath);
                    return;
                }

                RevealFile(targetPath);
            }
            catch (Exception ex)
            {
                ShowError(FlowBloxResourceUtil.GetLocalizedString("Error_OpenTemplateInExplorerFailed", typeof(Texts)), ex.Message);
            }
        }

        private void RemoveInputFiles(object selection)
        {
            if (_project == null || IsReadOnly)
                return;

            try
            {
                // Removing rows changes the grid's live selection, so capture every selected entry first.
                FlowBloxInputFile[] filesToRemove;
                if (selection is System.Collections.IEnumerable selectedItems)
                {
                    filesToRemove = selectedItems.OfType<FlowBloxInputFile>().ToArray();
                }
                else
                {
                    filesToRemove = SelectedInputFile == null
                        ? Array.Empty<FlowBloxInputFile>()
                        : new[] { SelectedInputFile };
                }

                foreach (var inputFile in filesToRemove)
                {
                    InputFiles.Remove(inputFile);
                    _project.InputFiles?.Remove(inputFile);
                }

                SelectedInputFile = null;

                // We do not delete the already materialized file automatically,
                // because it might contain user changes. Only the managed input file entry is removed.
            }
            catch (Exception ex)
            {
                ShowError(FlowBloxResourceUtil.GetLocalizedString("Error_RemoveTemplateFailed", typeof(Texts)), ex.Message);
            }
        }

        private void ExecuteSelectedInputFileCommand()
        {
            if (!IsReadOnly)
                ExecuteInputFileCommand(SelectedInputFile);
        }

        public async void ExecuteInputFileCommand(FlowBloxInputFile inputFile)
        {
            if (inputFile == null)
                return;

            if (IsReadOnly)
                return;

            try
            {
                var rawCommand = inputFile.Command ?? string.Empty;
                if (string.IsNullOrWhiteSpace(rawCommand))
                {
                    ShowNotification(FlowBloxResourceUtil.GetLocalizedString("Message_InputFileCommandMissing", typeof(Texts)));
                    return;
                }

                SetBusy(true);
                var result = await Task.Run(() => FlowBloxInputFileCommandExecutor.Execute(_project, inputFile));

                if (result.Success)
                {
                    ShowNotification(FlowBloxResourceUtil.GetLocalizedString("Message_InputFileCommandSuccess", typeof(Texts)));
                    return;
                }

                var details = !string.IsNullOrWhiteSpace(result.ExceptionMessage)
                    ? result.ExceptionMessage
                    : $"ExitCode={result.ExitCode}";

                if (!string.IsNullOrWhiteSpace(result.StandardError))
                    details += Environment.NewLine + result.StandardError;

                ShowError(FlowBloxResourceUtil.GetLocalizedString("Error_ExecuteInputFileCommandFailed", typeof(Texts)), details);
            }
            catch (Exception ex)
            {
                ShowError(FlowBloxResourceUtil.GetLocalizedString("Error_ExecuteInputFileCommandFailed", typeof(Texts)), ex.Message);
            }
            finally
            {
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            _isBusy = busy;
            OnPropertyChanged(nameof(IsBusy));
            OnPropertyChanged(nameof(IsReadOnly));
            InvalidateCommands();
            CloseCommand.Invalidate();
        }

        public IReadOnlyList<FlowBloxInputFilePlaceholderElement> GetInputFilePlaceholderElements(FlowBloxInputFile inputFile)
        {
            return _project?.GetInputFilePlaceholderElements(inputFile) ?? Array.Empty<FlowBloxInputFilePlaceholderElement>();
        }

        protected abstract void RequestClose();
        protected abstract void OpenDirectory(string directory);
        protected abstract void RevealFile(string path);
        protected abstract Task<InputFileContent> ReadUploadAsync();
        protected abstract Task<bool> WriteDownloadAsync(string fileName, byte[] content);
        protected abstract Task<FlowBloxInputFileSource> SelectInheritanceSourceAsync(IEnumerable<FlowBloxInputFileSource> sources);
        protected abstract void ShowNotification(string message);
        protected abstract void ShowError(string titleOrMessage, string details);

        public void Dispose()
        {
            foreach (var file in InputFiles)
                file.PropertyChanged -= InputFilePropertyChanged;
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

        private void InvalidateCommands()
        {
            CreateInputFileCommand?.Invalidate();
            UploadInputFileCommand?.Invalidate();
            InheritInputFileCommand?.Invalidate();
            DownloadInputFileCommand?.Invalidate();
            OpenInputFileInExplorerCommand?.Invalidate();
            RemoveInputFileCommand?.Invalidate();
            ExecuteInputFileCommandCommand?.Invalidate();
        }
    }
}

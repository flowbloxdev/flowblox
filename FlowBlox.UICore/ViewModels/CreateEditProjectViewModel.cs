using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using FlowBlox.Core.Models.Project;
using FlowBlox.UICore.Shared.Commands;
using Texts = FlowBlox.UICore.Shared.Resources.ProjectFormTexts;

namespace FlowBlox.UICore.ViewModels;

public class CreateEditProjectViewModel : INotifyPropertyChanged
{
    private readonly FlowBloxProject _project;
    private readonly Action<bool> _close;
    private string _projectName;
    private string _errorText = string.Empty;

    public CreateEditProjectViewModel(FlowBloxProject project, bool isEditing, Action<bool> close)
    {
        _project = project ?? throw new ArgumentNullException(nameof(project));
        _close = close;
        Title = isEditing ? Texts.Get("EditTitle") : Texts.Get("CreateTitle");
        _projectName = project.ProjectName ?? string.Empty;
        Author = project.Author ?? string.Empty;
        Description = project.ProjectDescription ?? string.Empty;
        ShortDescription = project.AssistantMetadata.ShortDescription ?? string.Empty;
        Notice = project.Notice ?? string.Empty;
        ApplyCommand = new RelayCommand(Apply);
        CancelCommand = new RelayCommand(() => _close(false));
        CreateInputDirectoryCommand = new RelayCommand(() => CreateDirectory(InputDirectory, synchronizeInputFiles: true), () => CanCreateInputDirectory);
        CreateOutputDirectoryCommand = new RelayCommand(() => CreateDirectory(OutputDirectory), () => CanCreateOutputDirectory);
        OpenInputDirectoryCommand = new RelayCommand(() => OpenDirectory(InputDirectory, synchronizeInputFiles: true), () => Directory.Exists(InputDirectory));
        OpenOutputDirectoryCommand = new RelayCommand(() => OpenDirectory(OutputDirectory), () => Directory.Exists(OutputDirectory));
    }

    public string Title { get; }
    public string ProjectName
    {
        get => _projectName;
        set
        {
            if (_projectName == value) return;
            _projectName = value;
            ErrorText = string.Empty;
            OnPropertyChanged();
            RefreshDirectories();
        }
    }

    public string Author { get; set; }
    public string Description { get; set; }
    public string ShortDescription { get; set; }
    public string Notice { get; set; }
    public string InputDirectory => _project.GetProjectInputDirectory(ProjectName);
    public string OutputDirectory => _project.GetProjectOutputDirectory(ProjectName);
    public bool CanCreateInputDirectory => !string.IsNullOrWhiteSpace(InputDirectory) && !Directory.Exists(InputDirectory);
    public bool CanCreateOutputDirectory => !string.IsNullOrWhiteSpace(OutputDirectory) && !Directory.Exists(OutputDirectory);
    public string ErrorText
    {
        get => _errorText;
        private set { _errorText = value; OnPropertyChanged(); }
    }

    public RelayCommand ApplyCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand CreateInputDirectoryCommand { get; }
    public RelayCommand CreateOutputDirectoryCommand { get; }
    public RelayCommand OpenInputDirectoryCommand { get; }
    public RelayCommand OpenOutputDirectoryCommand { get; }

    private void Apply()
    {
        if (string.IsNullOrWhiteSpace(ProjectName))
        {
            ErrorText = Texts.Get("InvalidName");
            return;
        }

        _project.ProjectName = ProjectName;
        _project.Author = Author;
        _project.ProjectDescription = Description;
        _project.AssistantMetadata.ShortDescription = ShortDescription;
        _project.Notice = Notice;
        _close(true);
    }

    private void CreateDirectory(string path, bool synchronizeInputFiles = false) => RunDirectoryAction(() =>
    {
        if (synchronizeInputFiles)
            FlowBloxInputFileHelper.PrepareInputDirectory(_project, path);
        else
            Directory.CreateDirectory(path);
    }, synchronizeInputFiles);
    private void OpenDirectory(string path, bool synchronizeInputFiles = false) => RunDirectoryAction(() =>
    {
        if (synchronizeInputFiles)
            path = FlowBloxInputFileHelper.PrepareInputDirectory(_project, path);
        if (Directory.Exists(path)) Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }, synchronizeInputFiles);

    private void RunDirectoryAction(Action action, bool inputDirectory = false)
    {
        try
        {
            action();
            ErrorText = string.Empty;
        }
        catch (Exception ex) when (inputDirectory || ex is IOException or UnauthorizedAccessException or ArgumentException or
                                   NotSupportedException or System.ComponentModel.Win32Exception or System.Security.SecurityException)
        {
            if (inputDirectory)
            {
                ErrorText = string.Empty;
                FlowBlox.UICore.Utilities.InputDirectoryErrorReporter.Show(ex, InputDirectory);
            }
            else
            {
                FlowBlox.Core.Logging.FlowBloxLogManager.Instance.GetLogger().Error("Failed to create or open a project directory.", ex);
                ErrorText = string.Format(Texts.Get("DirectoryError"), ex.Message);
            }
        }
        finally { RefreshDirectories(); }
    }

    public void RefreshDirectories()
    {
        OnPropertyChanged(nameof(InputDirectory));
        OnPropertyChanged(nameof(OutputDirectory));
        OnPropertyChanged(nameof(CanCreateInputDirectory));
        OnPropertyChanged(nameof(CanCreateOutputDirectory));
        foreach (var command in new[] { CreateInputDirectoryCommand, CreateOutputDirectoryCommand, OpenInputDirectoryCommand, OpenOutputDirectoryCommand })
            command?.Invalidate();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

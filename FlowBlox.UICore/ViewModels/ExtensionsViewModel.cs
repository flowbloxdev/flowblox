using RelayCommand = FlowBlox.UICore.Shared.Commands.RelayCommand;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Enums;
using System.Collections.Specialized;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Repository;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Validation;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Provider.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Utilities;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace FlowBlox.UICore.ViewModels
{
    public abstract class ExtensionsViewModelBase : INotifyPropertyChanged, IDisposable
    {
        private string _searchText;
        private FbExtensionResult _selectedExtension;
        private FbVersionResult _selectedVersion;
        private readonly DialogMessages _messages = new(typeof(Shared.Resources.ExtensionTexts), "ExtensionsWindow_Title");
        private FlowBloxProject _project;
        private readonly Action<FlowBloxProject> _prepareProjectForSave;
        private readonly Action<FlowBloxProject> _restoreProjectAfterSaveAttempt;
        private bool _hasExtensionChanged;

        public bool HasProjectReference => _project != null;
        public bool HasSearchResults => SearchResults.Count > 0;
        public bool CanManageOwnExtensions => ActiveUser != null;

        public string SearchText
        {
            get => _searchText;
            set
            {
                _searchText = value;
                OnPropertyChanged();
            }
        }

        private List<FbExtensionResult> _searchResults = new();
        private readonly ProjectSpaceUserNameCache _creatorNameCache = new();
        private IReadOnlyDictionary<int, string> _creatorNames = new Dictionary<int, string>();

        public IReadOnlyDictionary<int, string> CreatorNames => _creatorNames;

        public List<FbExtensionResult> SearchResults
        {
            get => _searchResults;
            set
            {
                _searchResults = value?
                    .OrderByDescending(extension => ProjectSpaceRelevance.GetScore(extension.DownloadCount, extension.Relevance))
                    .ToList() ?? new List<FbExtensionResult>();
                _creatorNames = new Dictionary<int, string>();
                OnPropertyChanged();
                OnPropertyChanged(nameof(CreatorNames));
                OnPropertyChanged(nameof(HasSearchResults));
            }
        }
        public FbExtensionResult SelectedExtension
        {
            get => _selectedExtension;
            set
            {
                if (_selectedExtension != value)
                {
                    _selectedExtension = value;

                    if (_selectedExtension != null)
                    {
                        var installedExtension = this.InstalledExtensions.SingleOrDefault(x => x.ExtensionGuid == _selectedExtension.Guid);

                        SelectedVersion = _selectedExtension.Versions
                            .OrderBy(x => x.Version)
                            .LastOrDefault(x => installedExtension == null || x.Version == installedExtension.Version);
                    }

                    OnPropertyChanged();
                    OnPropertyChanged(nameof(IsExtensionSelected));
                    if (_selectedExtension == null)
                        SelectedVersion = null;
                }
                
            }
        }

        public FbVersionResult SelectedVersion
        {
            get => _selectedVersion;
            set
            {
                if (_selectedVersion != value)
                {
                    _selectedVersion = value;
                    OnPropertyChanged();
                }
            }
        }

        public bool IsExtensionSelected => SelectedExtension != null;

        public ObservableCollection<FlowBloxProjectExtension> OfflineExtensions { get; set; }

        public ObservableCollection<FlowBloxProjectExtension> InstalledExtensions { get; set; }

        public ICommand AddExtensionCommand { get; private set; }
        public ICommand UpdateExtensionCommand { get; private set; }
        public ICommand RemoveExtensionCommand { get; private set; }
        public ICommand AddOfflineExtensionCommand { get; private set; }
        public ICommand RemoveOfflineExtensionCommand { get; private set; }
        public ICommand SelectFilePathCommand { get; private set; }
        public ICommand UninstallExtensionCommand { get; private set; }
        public RelayCommand SearchCommand { get; }
        public ICommand RegisterCommand { get; private set; }
        public ICommand LoginCommand { get; private set; }
        public RelayCommand ManageOwnExtensionsCommand { get; }
        public ICommand LogoutCommand { get; private set; }
        public RelayCommand CloseCommand { get; }
        public RelayCommand ReloadExtensionsCommand { get; private set; }

        public FbUserData ActiveUser
        {
            get => FlowBloxAccountManager.Instance.GetActiveUser(ApiUrl);
            set
            {
                FlowBloxAccountManager.Instance.SetActiveUser(ApiUrl, value);
                OnPropertyChanged(nameof(ActiveUser));
                OnPropertyChanged(nameof(CanManageOwnExtensions));
                OnPropertyChanged(nameof(CanLogin));
                OnPropertyChanged(nameof(CanLogout));
            }
        }

        public string UserToken
        {
            get => FlowBloxAccountManager.Instance.GetUserToken(ApiUrl);
            set
            {
                FlowBloxAccountManager.Instance.SetUserToken(ApiUrl, value);
                OnPropertyChanged(nameof(UserToken));
            }
        }

        private FbApiMetadata _apiMetadata;
        public FbApiMetadata ApiMetadata
        {
            get => _apiMetadata;
            private set
            {
                if (!ReferenceEquals(_apiMetadata, value))
                {
                    _apiMetadata = value;
                    OnPropertyChanged(nameof(ApiMetadata));
                    OnPropertyChanged(nameof(CanLogin));
                    OnPropertyChanged(nameof(CanRegister));
                    OnPropertyChanged(nameof(CanLogout));
                }
            }
        }

        public bool CanLogin => ApiMetadata?.Capabilities?.CanLogin == true && ActiveUser == null;
        public bool CanRegister => ApiMetadata?.Capabilities?.CanRegister == true;
        public bool CanLogout => ApiMetadata?.Capabilities?.CanLogin == true && ActiveUser != null;

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            InvalidateCommands();
        }

        protected ExtensionsViewModelBase(
            FlowBloxProject project = null,
            Action<FlowBloxProject> prepareProjectForSave = null,
            Action<FlowBloxProject> restoreProjectAfterSaveAttempt = null,
            bool loadRemoteData = true) : this()
        {
            _project = project;
            _prepareProjectForSave = prepareProjectForSave;
            _restoreProjectAfterSaveAttempt = restoreProjectAfterSaveAttempt;
            OnPropertyChanged(nameof(HasProjectReference));

            if (_project != null)
                LoadExtensions(project);

            foreach (var extension in InstalledExtensions)
                extension.PropertyChanged += OnExtensionChanged;
            InstalledExtensions.CollectionChanged += OnInstalledExtensionsChanged;

            if (loadRemoteData)
            {
                ExecuteSearch();
                _ = LoadApiMetadataAsync();
            }
        }

        private async Task LoadApiMetadataAsync()
        {
            ApiMetadata = await ApiMetadataHelper.LoadApiMetadataAsync(_flowBloxWebApiService.Value);

            if (ApiMetadata == null)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    FlowBloxResourceUtil.GetLocalizedString("Error_LoadApiMetadataFailed", typeof(Shared.Resources.ExtensionTexts)));
            }
        }

        protected ExtensionsViewModelBase()
        {
            SearchCommand = new RelayCommand(ExecuteSearch);

            RegisterCommand = new RelayCommand(async () =>
            {
                var native = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IAccountDialogs>();
                if (native != null)
                {
                    await native.RegisterAsync(ApiUrl);
                    return;
                }
            });

            LoginCommand = new RelayCommand(ExecuteLogin);
            ManageOwnExtensionsCommand = new RelayCommand(ManageOwnExtensions);

            LogoutCommand = new RelayCommand(() =>
            {
                ActiveUser = null;
                UserToken = null;
            });

            CloseCommand = new RelayCommand(RequestClose);
            

            // Initialisierung der ObservableCollections
            OfflineExtensions = new ObservableCollection<FlowBloxProjectExtension>();
            InstalledExtensions = new ObservableCollection<FlowBloxProjectExtension>();

            // Initialisierung der Commands
            AddExtensionCommand = new RelayCommand(AddExtension, CanAddExtension);
            UpdateExtensionCommand = new RelayCommand(UpdateExtension, CanUpdateExtension);
            RemoveExtensionCommand = new RelayCommand(RemoveExtension, CanRemoveExtension);

            AddOfflineExtensionCommand = new RelayCommand(AddOfflineExtension);
            RemoveOfflineExtensionCommand = new RelayCommand(RemoveOfflineExtension, CanModifyExtension);
            SelectFilePathCommand = new RelayCommand(SelectFilePath, CanModifyExtension);
            
            UninstallExtensionCommand = new RelayCommand(UninstallExtension, CanUninstallExtension);
            ReloadExtensionsCommand = new RelayCommand(ReloadExtensions, CanReloadExtensions);
        }

        private async void ManageOwnExtensions(object obj)
        {
            var native = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IExtensionDialogs>();
            if (native != null)
            {
                await native.ManageAsync(UserToken, ActiveUser);
                return;
            }

        }

        private static string ApiUrl => FlowBloxOptions.GetOptionInstance()
            .OptionCollection[OptionsConstants.ApiExtensionServiceBaseUrl]
            .Value;

        private Lazy<FlowBloxWebApiService> _flowBloxWebApiService = new Lazy<FlowBloxWebApiService>(() =>
        {
            return new FlowBloxWebApiService(ApiUrl);
        });

        private async void ExecuteSearch()
        {
            var searchResultsResp = await _flowBloxWebApiService.Value.GetExtensionsAsync(searchForName: SearchText);
            if (searchResultsResp.Success && searchResultsResp.ResultObject != null)
            {
                SearchResults = searchResultsResp.ResultObject;
                _ = LoadCreatorNamesAsync(SearchResults, ApiUrl);
            }
        }

        private async Task LoadCreatorNamesAsync(List<FbExtensionResult> extensions, string endpoint)
        {
            var names = new Dictionary<int, string>();
            foreach (var userId in extensions.Where(item => item.CreatedBy.HasValue).Select(item => item.CreatedBy.Value).Distinct())
            {
                var name = await _creatorNameCache.GetDisplayNameAsync(endpoint, userId);
                if (!ReferenceEquals(SearchResults, extensions)
                    || FlowBloxApiUrlNomalizer.Normalize(endpoint) != FlowBloxApiUrlNomalizer.Normalize(ApiUrl))
                    return;

                if (!string.IsNullOrWhiteSpace(name))
                {
                    names[userId] = name;
                    _creatorNames = new Dictionary<int, string>(names);
                    OnPropertyChanged(nameof(CreatorNames));
                }
            }
        }

        private async void ExecuteLogin()
        {
            var native = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IAccountDialogs>();
            if (native != null)
            {
                var result = await native.LoginAsync(ApiUrl);
                if (result != null)
                {
                    ActiveUser = result.User;
                    UserToken = result.Token;
                }
                return;
            }

        }

        protected abstract void RequestClose();
        protected abstract Task<string> SelectLibraryAsync();
        protected abstract void Restart(string argument);

        private void InvalidateCommands()
        {
            foreach (var command in new ICommand[]
            {
                AddExtensionCommand, UpdateExtensionCommand, RemoveExtensionCommand,
                AddOfflineExtensionCommand, RemoveOfflineExtensionCommand, SelectFilePathCommand,
                UninstallExtensionCommand, SearchCommand, RegisterCommand, LoginCommand,
                ManageOwnExtensionsCommand, LogoutCommand, CloseCommand, ReloadExtensionsCommand
            })
                (command as RelayCommand)?.Invalidate();
        }

        private void OnExtensionChanged(object sender, PropertyChangedEventArgs args)
        {
            _hasExtensionChanged = true;
            InvalidateCommands();
        }

        private void OnInstalledExtensionsChanged(object sender, NotifyCollectionChangedEventArgs args)
        {
            if (args.OldItems != null)
                foreach (FlowBloxProjectExtension extension in args.OldItems)
                    extension.PropertyChanged -= OnExtensionChanged;
            if (args.NewItems != null)
                foreach (FlowBloxProjectExtension extension in args.NewItems)
                    extension.PropertyChanged += OnExtensionChanged;
            _hasExtensionChanged = true;
            InvalidateCommands();
        }

        public void Dispose()
        {
            InstalledExtensions.CollectionChanged -= OnInstalledExtensionsChanged;
            foreach (var extension in InstalledExtensions)
                extension.PropertyChanged -= OnExtensionChanged;
        }

        private bool CanReloadExtensions() => HasProjectReference && _hasExtensionChanged;

        
        private async void ReloadExtensions()
        {
            try
            {
                var reloadResult = _project.ReloadExtensions();
                if (!reloadResult.Success)
                {
                    if (reloadResult.RemainingAssemblies.Any())
                    {
                        var activeProject = FlowBloxProjectManager.Instance.ActiveProject;
                        if (activeProject != null)
                        {
                            var errorMessage = string.Format(
                                FlowBloxResourceUtil.GetLocalizedString("Message_RemainingAssemblies_RestartPrompt", typeof(Shared.Resources.ExtensionTexts)),
                                string.Join(", ", reloadResult.RemainingAssemblies));

                            bool? restartConfirmed = await _messages.QuestionAsync(
                                FlowBloxResourceUtil.GetLocalizedString("ExtensionsWindow_Title", typeof(Shared.Resources.ExtensionTexts)),
                                errorMessage,
                                Shared.Resources.OptionsTexts.Get("Value_Yes"),
                                Shared.Resources.OptionsTexts.Get("Value_No"));

                            if (restartConfirmed == true)
                            {
                                // If ActiveProjectPath is not set, the project is assumed to be managed via ProjectSpace.
                                // In this case, the project must have a valid ProjectSpaceGuid and will be saved using
                                // the ProjectSpace API instead of the local file system.
                                var projectPath = FlowBloxProjectManager.Instance.ActiveProjectPath;
                                bool saveToProjectSpace = string.IsNullOrWhiteSpace(projectPath);
                                try
                                {
                                    _prepareProjectForSave?.Invoke(activeProject);
                                    try
                                    {
                                        if (saveToProjectSpace)
                                        {
                                            if (activeProject.ProjectSpaceGuid == null)
                                                throw new InvalidOperationException(
                                                    "Cannot save project to ProjectSpace because the ProjectSpaceGuid is missing. " +
                                                    "When ActiveProjectPath is not set, a valid ProjectSpaceGuid is required to perform a ProjectSpace save.");

                                            await activeProject.SaveToProjectSpaceAsync(activeProject.ProjectSpaceGuid, UserToken, _flowBloxWebApiService.Value);
                                        }
                                        else
                                        {
                                            activeProject.Save(projectPath);
                                        }
                                    }
                                    finally
                                    {
                                        _restoreProjectAfterSaveAttempt?.Invoke(activeProject);
                                    }
                                }
                                catch (Exception ex)
                                {
                                    var projectName = !string.IsNullOrWhiteSpace(activeProject.ProjectName) ? 
                                        activeProject.ProjectName : 
                                        "Unknown Project";

                                    var target = saveToProjectSpace ? 
                                        $"{projectName} - ProjectSpace: {activeProject.ProjectSpaceGuid}" : 
                                        projectPath;

                                    var projectSaveFailedErrorMessage = string.Format(
                                        FlowBloxResourceUtil.GetLocalizedString("Message_ProjectSaveFailed", typeof(Shared.Resources.ExtensionTexts)),
                                        target, ex.Message);

                                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, projectSaveFailedErrorMessage);

                                    return;
                                }

                                Restart(saveToProjectSpace
                                    ? $"--projectSpaceGuid={activeProject.ProjectSpaceGuid}"
                                    : $"--project={projectPath}");
                                return;
                            }
                        }
                        else
                        {
                            var fallbackMessage = string.Format(
                                FlowBloxResourceUtil.GetLocalizedString("Message_RemainingAssemblies", typeof(Shared.Resources.ExtensionTexts)),
                                string.Join(", ", reloadResult.RemainingAssemblies));

                            await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, fallbackMessage);
                        }
                    }

                    if (reloadResult.UnloadableExtensions.Any())
                    {
                        var errorMessage = string.Format(FlowBloxResourceUtil.GetLocalizedString("Message_UnloadableExtensions", typeof(Shared.Resources.ExtensionTexts)), string.Join(", ", reloadResult.UnloadableExtensions));
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, errorMessage);
                    }
                }
                else
                {
                    this._hasExtensionChanged = false;
                    this.ReloadExtensionsCommand.Invalidate();
                }
            }
            catch (Exception ex)
            {
                string errorMessage = FlowBloxResourceUtil.GetLocalizedString("Message_ReloadExtensions_Failed", typeof(Shared.Resources.ExtensionTexts));
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, errorMessage);
                FlowBloxLogManager.Instance.GetLogger().Error(errorMessage, ex);
            }
        }

        private void LoadExtensions(FlowBloxProject project)
        {
            foreach (var ext in project.Extensions)
            {
                if (!ext.Online)
                    OfflineExtensions.Add(ext);

                InstalledExtensions.Add(ext);


            }

            OfflineExtensions.CollectionChanged += (s, e) => UpdateProjectExtensions(project);
            InstalledExtensions.CollectionChanged += (s, e) => UpdateProjectExtensions(project);
        }

        private void UpdateProjectExtensions(FlowBloxProject project)
        {
            project.Extensions = InstalledExtensions.ToList();
        }

        private void AddOfflineExtension()
        {
            var newExtension = new FlowBloxProjectExtension();
            OfflineExtensions.Add(newExtension);
            InstalledExtensions.Add(newExtension);
        }

        private void RemoveOfflineExtension(object parameter)
        {
            if (parameter is FlowBloxProjectExtension extension)
            {
                OfflineExtensions.Remove(extension);
                InstalledExtensions.Remove(extension);
            }
        }

        private async void SelectFilePath(object parameter)
        {
            if (parameter is FlowBloxProjectExtension extension)
            {
                var path = await SelectLibraryAsync();
                if (!string.IsNullOrEmpty(path))
                {
                    extension.OfflineExtensionPath = path;
                    extension.Name = Path.GetFileNameWithoutExtension(path);
                    var versionInfo = FileVersionInfo.GetVersionInfo(path);
                    extension.Version = versionInfo.ProductVersion;
                    OnPropertyChanged(nameof(OfflineExtensions));
                }
            }
        }

        private async Task<bool> ValidateExtensionDeletion(FlowBloxProjectExtension extension)
        {
            var registry = FlowBloxRegistryProvider.GetRegistry();
            var logger = FlowBloxLogManager.Instance.GetLogger();
            var validator = new ExtensionDeleteValidator(registry, logger);
            var result = validator.Validate(extension.Name);

            if (result != ValidationResult.Success)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, result.ErrorMessage);
                return false;
            }

            return true;
        }

        private bool CanUninstallExtension(object parameter) => parameter is FlowBloxProjectExtension;

        private async void UninstallExtension(object parameter)
        {
            if (parameter is FlowBloxProjectExtension extension)
            {
                if (await ValidateExtensionDeletion(extension))
                {
                    InstalledExtensions.Remove(extension);

                    if (!extension.Online)
                        OfflineExtensions.Remove(extension);
                }
            }
        }

        private bool CanAddExtension(object parameter)
        {
            return SelectedVersion != null && !InstalledExtensions.Any(e =>
                e.ExtensionGuid == SelectedExtension.Guid && e.Version == SelectedVersion.Version);
        }

        private ExtensionRepository _extensionRepository;
        private ExtensionCompatibilityValidator _compatibilityValidator;
        private ExtensionDependencyPresenceValidator _dependencyPresenceValidator;
        private void CreateExtensionRepositoryAsync()
        {
            _extensionRepository = new ExtensionRepository(_flowBloxWebApiService.Value);
            if (SelectedExtension != null)
                _extensionRepository.AddExtension(SelectedExtension);

            _compatibilityValidator = new ExtensionCompatibilityValidator(_extensionRepository);
            _dependencyPresenceValidator = new ExtensionDependencyPresenceValidator();
        }

        private async void AddExtension(object parameter)
        {
            if (SelectedVersion != null)
            {
                try
                {
                    CreateExtensionRepositoryAsync();

                    var dependencyPresenceValidationResult = _dependencyPresenceValidator.Validate(SelectedExtension, SelectedVersion, InstalledExtensions);
                    if (dependencyPresenceValidationResult != ValidationResult.Success)
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, dependencyPresenceValidationResult.ErrorMessage);
                        return;
                    }

                    // Validierung der Kompatibilität
                    var validationResult = await _compatibilityValidator.ValidateAsync(SelectedExtension, SelectedVersion, InstalledExtensions);
                    if (validationResult != ValidationResult.Success)
                    {
                        // Fehleranzeige mit MessageBoxHelper
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, validationResult.ErrorMessage);
                        return;
                    }

                    // Mappe die Dependencies von SelectedVersion auf FlowBloxProjectExtensionDependency
                    var dependencies = SelectedVersion.Dependencies
                        .Select(dep => new FlowBloxProjectExtensionDependency(
                            endpointUri: _flowBloxWebApiService.Value.BaseUrl,
                            extensionName: dep.ExtensionName,
                            extensionGuid: dep.ExtensionGuid,
                            version: dep.Version))
                        .ToList();

                    var newExtension = new FlowBloxProjectExtension
                    {
                        EndpointUri = _flowBloxWebApiService.Value.BaseUrl,
                        ExtensionGuid = SelectedExtension.Guid,
                        Name = SelectedExtension.Name,
                        Version = SelectedVersion.Version,
                        Dependencies = dependencies
                    };

                    InstalledExtensions.Add(newExtension);
                    _hasExtensionChanged = true;
                    InvalidateCommands();
                }
                catch (Exception ex)
                {
                    string errorMessage = FlowBloxResourceUtil.GetLocalizedString("Message_AddExtension_Failed", typeof(Shared.Resources.ExtensionTexts));
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, errorMessage);
                    FlowBloxLogManager.Instance.GetLogger().Error(errorMessage, ex);
                }
            }
        }

        private bool CanRemoveExtension(object parameter)
        {
            return SelectedVersion != null && InstalledExtensions.Any(e =>
                e.ExtensionGuid == SelectedExtension.Guid && e.Version == SelectedVersion.Version);
        }

        private async void RemoveExtension(object parameter)
        {
            var extensionToRemove = InstalledExtensions.FirstOrDefault(e =>
                e.ExtensionGuid == SelectedExtension.Guid && e.Version == SelectedVersion.Version);

            if (extensionToRemove != null)
            {
                if (await ValidateExtensionDeletion(extensionToRemove))
                {
                    InstalledExtensions.Remove(extensionToRemove);
                    _hasExtensionChanged = true;
                    InvalidateCommands();
                }
            }
        }

        private bool CanModifyExtension(object parameter) => parameter is FlowBloxProjectExtension;

        private bool CanUpdateExtension(object parameter)
        {
            return SelectedVersion != null && InstalledExtensions.Any(e =>
                e.ExtensionGuid == SelectedExtension.Guid && e.Version != SelectedVersion.Version);
        }

        private async void UpdateExtension(object parameter)
        {
            if (SelectedVersion != null)
            {
                try
                {
                    CreateExtensionRepositoryAsync();

                    var dependencyPresenceValidationResult = _dependencyPresenceValidator.Validate(SelectedExtension, SelectedVersion, InstalledExtensions);
                    if (dependencyPresenceValidationResult != ValidationResult.Success)
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, dependencyPresenceValidationResult.ErrorMessage);
                        return;
                    }

                    // Compatibility validation
                    var validationResult = await _compatibilityValidator.ValidateAsync(SelectedExtension, SelectedVersion, InstalledExtensions);
                    if (validationResult != ValidationResult.Success)
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, validationResult.ErrorMessage);
                        return;
                    }

                    var extensionToUpdate = InstalledExtensions.FirstOrDefault(e =>
                        e.ExtensionGuid == SelectedExtension.Guid);

                    if (extensionToUpdate != null)
                    {
                        extensionToUpdate.Version = SelectedVersion.Version;
                        extensionToUpdate.Dependencies = SelectedVersion.Dependencies
                            .Select(dep => new FlowBloxProjectExtensionDependency(
                                endpointUri: _flowBloxWebApiService.Value.BaseUrl,
                                extensionName: dep.ExtensionName,
                                extensionGuid: dep.ExtensionGuid,
                                version: dep.Version))
                            .ToList();

                        _hasExtensionChanged = true;
                        InvalidateCommands();
                    }
                }
                catch(Exception ex)
                {
                    string errorMessage = FlowBloxResourceUtil.GetLocalizedString("Message_UpdateExtension_Failed", typeof(Shared.Resources.ExtensionTexts));
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, errorMessage);
                    FlowBloxLogManager.Instance.GetLogger().Error(errorMessage, ex);
                }
            }
        }
    }
}

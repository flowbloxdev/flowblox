using FlowBlox.Core.Constants;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Commands;
using FlowBlox.UICore.Utilities;
using MahApps.Metro.Controls;
using System.ComponentModel;
using System.Net;
using System.Runtime.CompilerServices;
using System.Windows;

namespace FlowBlox.UICore.ViewModels
{
    public class CreateOrUpdatePSProjectViewModel : INotifyPropertyChanged
    {
        private readonly Window _ownerWindow;
        private readonly FlowBloxProject _project;
        private readonly Action<FlowBloxProject> _prepareProjectForSave;
        private readonly Action<FlowBloxProject> _restoreProjectAfterSaveAttempt;

        private readonly string _initialProjectGuid;
        private readonly Guid _initialInternalProjectGuid;
        private readonly bool _hasPersistedProjectOrigin;
        private string _backupProjectGuid;
        private bool _newProjectIdentityCreated;

        private bool _suppressTabEffects;
        private bool _isBusy;
        private bool _isInitializing;
        private int _initializationVersion;
        private bool _existingProjectMissing;
        private bool _updateRestricted;
        private string _missingProjectHint;

        public string MissingProjectHint
        {
            get => _missingProjectHint;
            private set
            {
                _missingProjectHint = value;
                OnPropertyChanged();
            }
        }

        public RelayCommand CloseCommand { get; }
        public RelayCommand SaveCommand { get; }

        private string _errorText;
        public string ErrorText
        {
            get => _errorText;
            set
            {
                if (_errorText == value)
                    return;

                _errorText = value;
                OnPropertyChanged();
            }
        }

        private int _selectedTabIndex;
        public int SelectedTabIndex
        {
            get => _selectedTabIndex;
            set
            {
                if (_selectedTabIndex == value)
                    return;

                _selectedTabIndex = value;
                OnPropertyChanged();

                if (_suppressTabEffects)
                    return;

                if (_selectedTabIndex == 0)
                    ApplyCreateNewMode();
                else
                    ApplyUpdateExistingMode();
            }
        }

        public bool HasInitialProjectGuid => !string.IsNullOrWhiteSpace(_initialProjectGuid);

        /// <summary>
        /// Updating is offered only for the current user's working project in this API environment.
        /// </summary>
        public bool ShowUpdateTab => HasInitialProjectGuid && !_updateRestricted;

        public bool HasProjectGuid => !string.IsNullOrWhiteSpace(ProjectGuid);

        public bool CanSelectUpdateTab => ShowUpdateTab;

        private string _projectGuid;
        public string ProjectGuid
        {
            get => _projectGuid;
            set
            {
                if (_projectGuid == value)
                    return;

                _projectGuid = value;
                _existingProjectMissing = false;
                MissingProjectHint = string.Empty;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSave));
                OnPropertyChanged(nameof(HasProjectGuid));
                OnPropertyChanged(nameof(CanSelectUpdateTab));
                OnPropertyChanged(nameof(ShowUpdateTab));
            }
        }

        private string _projectName;
        public string ProjectName
        {
            get => _projectName;
            set
            {
                if (_projectName == value)
                    return;

                _projectName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSave));
            }
        }

        private string _projectDescription;
        public bool UseProjectDescriptionForProjectSpace
        {
            get => _project?.UseProjectDescriptionForProjectSpace ?? true;
            set
            {
                if (_project == null || _project.UseProjectDescriptionForProjectSpace == value)
                    return;
                _project.UseProjectDescriptionForProjectSpace = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ProjectDescription));
                OnPropertyChanged(nameof(CanSave));
            }
        }

        public string ProjectDescription
        {
            get => UseProjectDescriptionForProjectSpace ? _project?.ProjectDescription : _projectDescription;
            set
            {
                if (_projectDescription == value)
                    return;

                _projectDescription = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSave));
            }
        }

        private FbProjectClassification _classification;
        public FbProjectClassification Classification
        {
            get => _classification;
            set
            {
                _classification = value;
                OnPropertyChanged();
            }
        }

        private FbProjectVisibility _visibility = FbProjectVisibility.Private;
        public FbProjectVisibility Visibility
        {
            get => _visibility;
            set
            {
                if (_visibility == value)
                    return;

                _visibility = value;
                OnPropertyChanged();
            }
        }

        private string _createdAtText;
        public string CreatedAtText
        {
            get => _createdAtText;
            set
            {
                if (_createdAtText == value)
                    return;

                _createdAtText = value;
                OnPropertyChanged();
            }
        }

        private string _updatedAtText;
        public string UpdatedAtText
        {
            get => _updatedAtText;
            set
            {
                if (_updatedAtText == value)
                    return;

                _updatedAtText = value;
                OnPropertyChanged();
            }
        }

        public bool CanSave => ActiveUser != null
                               && !string.IsNullOrWhiteSpace(UserToken)
                               && !string.IsNullOrWhiteSpace(ProjectName)
                               && !string.IsNullOrWhiteSpace(ProjectDescription)
                               && !_existingProjectMissing
                               && !IsInitializing
                               && !IsBusy;

        public bool IsInitializing
        {
            get => _isInitializing;
            private set
            {
                _isInitializing = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSave));
                SaveCommand.Invalidate();
            }
        }

        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (_isBusy == value)
                    return;

                _isBusy = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSave));
                OnPropertyChanged(nameof(CanSelectUpdateTab));
                SaveCommand.Invalidate();
            }
        }

        public FbUserData ActiveUser
        {
            get => FlowBloxAccountManager.Instance.GetActiveUser(ApiUrl);
            set
            {
                FlowBloxAccountManager.Instance.SetActiveUser(ApiUrl, value);
                OnPropertyChanged(nameof(ActiveUser));
                OnPropertyChanged(nameof(CanSave));
            }
        }

        private bool IsLoggedIn => ActiveUser != null && !string.IsNullOrWhiteSpace(UserToken);

        public string UserToken
        {
            get => FlowBloxAccountManager.Instance.GetUserToken(ApiUrl);
            set
            {
                FlowBloxAccountManager.Instance.SetUserToken(ApiUrl, value);
                OnPropertyChanged(nameof(UserToken));
                OnPropertyChanged(nameof(CanSave));
            }
        }

        private static string ApiUrl => FlowBloxOptions.GetOptionInstance()
            .OptionCollection[OptionsConstants.ApiProjectServiceBaseUrl]
            .Value;

        private readonly Lazy<FlowBloxWebApiService> _flowBloxWebApiService = new Lazy<FlowBloxWebApiService>(() =>
        {
            return new FlowBloxWebApiService(ApiUrl);
        });

        public CreateOrUpdatePSProjectViewModel()
        {
            CloseCommand = new RelayCommand(() => _ownerWindow?.Close());
            SaveCommand = new RelayCommand(async () => await ExecuteSaveAsync());
        }

        public CreateOrUpdatePSProjectViewModel(
            Window ownerWindow,
            FlowBloxProject project,
            Action<FlowBloxProject> prepareProjectForSave = null,
            Action<FlowBloxProject> restoreProjectAfterSaveAttempt = null) : this()
        {
            _ownerWindow = ownerWindow;
            _project = project;
            _prepareProjectForSave = prepareProjectForSave;
            _restoreProjectAfterSaveAttempt = restoreProjectAfterSaveAttempt;
            _initialInternalProjectGuid = project.ProjectGuid;
            _hasPersistedProjectOrigin =
                !string.IsNullOrWhiteSpace(project.ProjectFilePath) ||
                !string.IsNullOrWhiteSpace(project.ProjectSpaceGuid);
            _updateRestricted = project.ProjectSpaceVersion.HasValue;

            // Only if the stored endpoint matches the current API environment, the existing ProjectSpaceGuid is considered valid for update.
            if (string.Equals(_project.ProjectSpaceEndpointUri, ApiUrl, StringComparison.OrdinalIgnoreCase))
            {
                _initialProjectGuid = project.ProjectSpaceGuid;
                ProjectGuid = _updateRestricted ? null : _initialProjectGuid;
            }

            // Auto-select tab: Update when GUID exists, otherwise Create.
            _suppressTabEffects = true;
            SelectedTabIndex = ShowUpdateTab ? 1 : 0;
            _suppressTabEffects = false;

            OnPropertyChanged(nameof(ShowUpdateTab));

            _ownerWindow.Loaded += InitializeOnLoaded;
        }

        private void InitializeOnLoaded(object sender, RoutedEventArgs e)
        {
            _ownerWindow.Loaded -= InitializeOnLoaded;
            InitializeFromLocalOrRemoteAsync();
            _ = EvaluateLoggedInAsync();
        }

        private async Task EvaluateLoggedInAsync()
        {
            if (IsLoggedIn)
                return;

            await ShowNotificationAsync(
                FlowBloxResourceUtil.GetLocalizedString(
                    "CreateOrUpdatePSProjectWindow_Message_LoginRequired",
                    typeof(Resources.CreateOrUpdatePSProjectWindow)));

            OnPropertyChanged(nameof(CanSave));
        }

        private async Task ShowErrorAsync(string message)
        {
            ErrorText = message;
            await MessageBoxHelper.ShowMessageBoxAsync((MetroWindow)_ownerWindow, MessageBoxType.Error, message);
        }

        private async Task ShowWarningAsync(string message)
        {
            await MessageBoxHelper.ShowMessageBoxAsync((MetroWindow)_ownerWindow, MessageBoxType.Question, message);
        }

        private async Task ShowNotificationAsync(string message)
        {
            ErrorText = string.Empty;
            await MessageBoxHelper.ShowMessageBoxAsync((MetroWindow)_ownerWindow, MessageBoxType.Notification, message);
        }

        private void ApplyCreateNewMode()
        {
            ErrorText = string.Empty;

            if (!string.IsNullOrWhiteSpace(ProjectGuid))
                _backupProjectGuid = ProjectGuid;

            ProjectGuid = null;
            CreatedAtText = string.Empty;
            UpdatedAtText = string.Empty;
            Visibility = FbProjectVisibility.Private;
            Classification = FbProjectClassification.Solution;

            InitializeFromLocalOrRemoteAsync();
        }

        private void ApplyUpdateExistingMode()
        {
            if (!ShowUpdateTab)
            {
                _suppressTabEffects = true;
                SelectedTabIndex = 0;
                _suppressTabEffects = false;
                ApplyCreateNewMode();
                return;
            }

            ErrorText = string.Empty;

            if (_newProjectIdentityCreated)
            {
                _project.ProjectGuid = _initialInternalProjectGuid;
                _newProjectIdentityCreated = false;
            }

            var restoreGuid = !string.IsNullOrWhiteSpace(_initialProjectGuid)
                ? _initialProjectGuid
                : _backupProjectGuid;

            if (string.IsNullOrWhiteSpace(restoreGuid))
            {
                _suppressTabEffects = true;
                SelectedTabIndex = 0;
                _suppressTabEffects = false;

                ApplyCreateNewMode();
                return;
            }

            ProjectGuid = restoreGuid;
            _project.ProjectSpaceGuid = restoreGuid;

            InitializeFromLocalOrRemoteAsync();
        }

        private async void InitializeFromLocalOrRemoteAsync()
        {
            if (!_ownerWindow.IsLoaded)
                return;

            var initializationVersion = ++_initializationVersion;
            var requestedGuid = ProjectGuid;
            ErrorText = string.Empty;

            if (!string.IsNullOrWhiteSpace(ProjectGuid) && !string.IsNullOrWhiteSpace(UserToken))
            {
                IsInitializing = true;
                var remoteResp = await _flowBloxWebApiService.Value.GetProjectAsync(
                    new FbProjectRequest { Guid = ProjectGuid },
                    UserToken);
                if (initializationVersion != _initializationVersion || ProjectGuid != requestedGuid)
                    return;

                if (remoteResp.Success && remoteResp.ResultObject != null)
                {
                    var remote = remoteResp.ResultObject;
                    var ownProjects = await _flowBloxWebApiService.Value.GetProjectsAsync(
                        UserToken,
                        mine: true,
                        searchForName: remote.Name);
                    if (initializationVersion != _initializationVersion || ProjectGuid != requestedGuid)
                        return;

                    IsInitializing = false;
                    var isOwnWorkingProject = ownProjects.Success
                        && ownProjects.ResultObject?.Any(candidate =>
                            string.Equals(candidate.Guid, requestedGuid, StringComparison.OrdinalIgnoreCase)) == true;
                    if (!isOwnWorkingProject)
                    {
                        _updateRestricted = true;
                        _suppressTabEffects = true;
                        SelectedTabIndex = 0;
                        OnPropertyChanged(nameof(ShowUpdateTab));
                        OnPropertyChanged(nameof(CanSelectUpdateTab));
                        _suppressTabEffects = false;
                        ApplyCreateNewMode();
                        return;
                    }

                    ProjectName = remote.Name;
                    ProjectDescription = remote.Description;
                    Visibility = remote.Visibility;
                    Classification = remote.Classification;
                    CreatedAtText = remote.CreatedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? string.Empty;
                    UpdatedAtText = remote.UpdatedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? string.Empty;
                    return;
                }
                else if (IsProjectNotFound(remoteResp))
                {
                    IsInitializing = false;
                    ShowMissingProjectHint();
                }
                else if (!remoteResp.Success)
                {
                    IsInitializing = false;
                    await ShowErrorAsync(ApiErrorMessageHelper.BuildErrorMessage(remoteResp.ErrorMessage));
                }
            }

            // Fallback: local project defaults
            IsInitializing = false;
            ProjectName = _project.ProjectName;
            ProjectDescription = _project.ProjectDescription;
            CreatedAtText = string.Empty;
            UpdatedAtText = string.Empty;
        }

        private async Task ExecuteSaveAsync()
        {
            ErrorText = string.Empty;
            if (_existingProjectMissing)
            {
                ShowMissingProjectHint();
                return;
            }

            if (ActiveUser == null || string.IsNullOrWhiteSpace(UserToken))
            {
                await ShowErrorAsync(
                    FlowBloxResourceUtil.GetLocalizedString(
                        "Error_NotLoggedIn",
                        typeof(Resources.CreateOrUpdatePSProjectWindow)));

                return;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(ProjectName) || string.IsNullOrWhiteSpace(ProjectDescription))
                {
                    await ShowErrorAsync(FlowBloxResourceUtil.GetLocalizedString(
                        "Error_NameDescriptionRequired", typeof(Resources.CreateOrUpdatePSProjectWindow)));
                    return;
                }
                IsBusy = true;
                await WarnIfExternalProjectReferencesExistAsync();

                if (string.IsNullOrWhiteSpace(ProjectGuid))
                {
                    // Create project metadata
                    var create = await _flowBloxWebApiService.Value.CreateProjectAsync(UserToken, new FbProjectCreateRequest
                    {
                        Name = ProjectName,
                        Description = ProjectDescription,
                        Classification = Classification,
                        Visibility = Visibility
                    });

                    if (create == null || !create.Success || string.IsNullOrWhiteSpace(create.ProjectGuid))
                    {
                        await ShowErrorAsync(
                            ApiErrorMessageHelper.BuildErrorMessage(
                                FlowBloxResourceUtil.GetLocalizedString("Error_CreateFailed", typeof(Resources.CreateOrUpdatePSProjectWindow)),
                                create?.ErrorMessage));

                        return;
                    }

                    ProjectGuid = create.ProjectGuid;
                }
                else
                {
                    // Update metadata
                    var updateMeta = await _flowBloxWebApiService.Value.UpdateProjectAsync(UserToken, new FbProjectChangeRequest
                    {
                        ProjectGuid = ProjectGuid,
                        Name = ProjectName,
                        Description = ProjectDescription,
                        Classification = Classification,
                        Visibility = Visibility
                    });

                    if (updateMeta == null || !updateMeta.Success)
                    {
                        if (IsProjectNotFound(updateMeta))
                        {
                            ShowMissingProjectHint();
                            return;
                        }

                        await ShowErrorAsync(
                            ApiErrorMessageHelper.BuildErrorMessage(
                                FlowBloxResourceUtil.GetLocalizedString("Error_UpdateFailed", typeof(Resources.CreateOrUpdatePSProjectWindow)),
                                updateMeta?.ErrorMessage));

                        return;
                    }
                }

                // Upload content ZIP
                _prepareProjectForSave?.Invoke(_project);
                FlowBloxWebApiService.ApiResponse saveContent;
                var generateNewProjectGuid = SelectedTabIndex == 0
                    && _hasPersistedProjectOrigin
                    && !_newProjectIdentityCreated;
                try
                {
                    saveContent = await _project.SaveToProjectSpaceAsync(
                        ProjectGuid,
                        UserToken,
                        _flowBloxWebApiService.Value,
                        generateNewProjectGuid);
                }
                finally
                {
                    _restoreProjectAfterSaveAttempt?.Invoke(_project);
                }

                if (saveContent == null || !saveContent.Success)
                {
                    if (IsProjectNotFound(saveContent))
                    {
                        ShowMissingProjectHint();
                        return;
                    }

                    await ShowErrorAsync(ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_UploadFailed", typeof(Resources.CreateOrUpdatePSProjectWindow)),
                        saveContent?.ErrorMessage));

                    return;
                }

                if (generateNewProjectGuid)
                    _newProjectIdentityCreated = true;

                // Refresh timestamps
                var remoteResp = await _flowBloxWebApiService.Value.GetProjectAsync(new FbProjectRequest { Guid = ProjectGuid }, UserToken);
                if (remoteResp.Success && remoteResp.ResultObject != null)
                {
                    var remote = remoteResp.ResultObject;

                    CreatedAtText = remote.CreatedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? string.Empty;
                    UpdatedAtText = remote.UpdatedAt?.ToString("yyyy-MM-dd HH:mm:ss") ?? string.Empty;
                }
                else if (!remoteResp.Success)
                {
                    if (IsProjectNotFound(remoteResp))
                    {
                        ShowMissingProjectHint();
                        return;
                    }

                    await ShowErrorAsync(ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_RefreshMetadataFailed", typeof(Resources.CreateOrUpdatePSProjectWindow)),
                        remoteResp.ErrorMessage));

                    return;
                }

                await ShowNotificationAsync(
                    FlowBloxResourceUtil.GetLocalizedString("Message_SaveSuccessful", typeof(Resources.CreateOrUpdatePSProjectWindow)));

                _ownerWindow.DialogResult = true;
                _ownerWindow.Close();
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Exception(ex);
                await ShowErrorAsync(ex.Message);
            }
            finally
            {
                IsBusy = false;
            }
        }

        private static bool IsProjectNotFound(FlowBloxWebApiService.ApiResponse response) =>
            response != null && !response.Success &&
            (response.ErrorCode == "PROJECT_NOT_FOUND" || response.StatusCode == HttpStatusCode.NotFound);

        private void ShowMissingProjectHint()
        {
            _existingProjectMissing = true;
            MissingProjectHint = string.Format(
                FlowBloxResourceUtil.GetLocalizedString("Hint_ProjectNotFound", typeof(Resources.CreateOrUpdatePSProjectWindow)),
                ProjectGuid,
                FlowBloxResourceUtil.GetLocalizedString("Tab_CreateNewProject", typeof(Resources.CreateOrUpdatePSProjectWindow)));
            OnPropertyChanged(nameof(CanSave));
            SaveCommand.Invalidate();
        }

        private async Task WarnIfExternalProjectReferencesExistAsync()
        {
            // We must warn before saving if ExecuteProjectFlowBlocks reference external project files.
            // Reason: The upload goes into Project Space; file path references may break and must be migrated to Project Space GUID references.

            var blocks = _project?.FlowBlocks?
                .OfType<ExecuteProjectFlowBlock>()
                .Where(x => !string.IsNullOrWhiteSpace(x.ProjectFile))
                .ToList();

            if (blocks == null || blocks.Count == 0)
                return;

            var maxExamples = 5;
            var examples = blocks
                .Take(maxExamples)
                .Select(x => x.ProjectFile?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            var exampleList = examples.Count > 0
                ? string.Join(Environment.NewLine, examples.Select(e => $"- {e}"))
                : "- (no example available)";

            var message = FlowBloxResourceUtil.GetLocalizedString(
                "CreateOrUpdatePSProjectWindow_Warning_ExternalProjectReferences",
                typeof(Resources.CreateOrUpdatePSProjectWindow));

            message = string.Format(
                message,
                blocks.Count,
                maxExamples,
                exampleList);

            await ShowWarningAsync(message);
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
            => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

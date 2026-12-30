using FlowBlox.Core.Constants;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.FlowBlocks;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Utilities;
using System.ComponentModel;
using System.Net;
using System.Runtime.CompilerServices;

namespace FlowBlox.UICore.ViewModels
{
    public class CreateOrUpdatePSProjectViewModel : INotifyPropertyChanged
    {
        private readonly Action<bool> _complete;
        private readonly DialogMessages _messages = new(typeof(Shared.Resources.ProjectPublishTexts), "Title");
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
        private int _initializationVersion;
        private bool _existingProjectMissing;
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

        public IReadOnlyList<FbProjectClassification> ClassificationValues { get; } = [FbProjectClassification.Solution, FbProjectClassification.Function];
        public IReadOnlyList<FbProjectVisibility> VisibilityValues { get; } = [FbProjectVisibility.Private, FbProjectVisibility.Public];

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
        /// If a project already has a Project Space GUID, we show the Update tab.
        /// If not, we are in Create-only mode and hide the Update tab completely.
        /// </summary>
        public bool ShowUpdateTab => HasInitialProjectGuid;

        public bool HasProjectGuid => !string.IsNullOrWhiteSpace(ProjectGuid);

        public bool CanSelectUpdateTab => HasProjectGuid || HasInitialProjectGuid;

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
                               && !IsBusy;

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
                SaveCommand.Invalidate();
                CloseCommand.Invalidate();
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
            CloseCommand = new RelayCommand(() => _complete?.Invoke(false), () => !IsBusy);
            SaveCommand = new RelayCommand(async () => await ExecuteSaveAsync());
        }

        public CreateOrUpdatePSProjectViewModel(
            Action<bool> complete,
            FlowBloxProject project,
            Action<FlowBloxProject> prepareProjectForSave = null,
            Action<FlowBloxProject> restoreProjectAfterSaveAttempt = null,
            bool deferInitialization = false) : this()
        {
            _complete = complete;
            _project = project;
            _prepareProjectForSave = prepareProjectForSave;
            _restoreProjectAfterSaveAttempt = restoreProjectAfterSaveAttempt;
            _initialInternalProjectGuid = project.ProjectGuid;
            _hasPersistedProjectOrigin =
                !string.IsNullOrWhiteSpace(project.ProjectFilePath) ||
                !string.IsNullOrWhiteSpace(project.ProjectSpaceGuid);

            // Only if the stored endpoint matches the current API environment, the existing ProjectSpaceGuid is considered valid for update.
            if (string.Equals(_project.ProjectSpaceEndpointUri, ApiUrl, StringComparison.OrdinalIgnoreCase))
            {
                _initialProjectGuid = project.ProjectSpaceGuid;
                ProjectGuid = _initialProjectGuid;
            }

            // Auto-select tab: Update when GUID exists, otherwise Create.
            _suppressTabEffects = true;
            SelectedTabIndex = HasInitialProjectGuid ? 1 : 0;
            _suppressTabEffects = false;

            OnPropertyChanged(nameof(ShowUpdateTab));

            if (!deferInitialization)
                Initialize();
        }

        public void Initialize()
        {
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
                    typeof(Shared.Resources.ProjectPublishTexts)));

            OnPropertyChanged(nameof(CanSave));
        }

        private async Task ShowErrorAsync(string message)
        {
            ErrorText = message;
            await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, message);
        }

        private async Task ShowWarningAsync(string message)
        {
            await _messages.ShowAsync(FlowBloxMessageBoxTypes.Warning, message);
        }

        private async Task ShowNotificationAsync(string message)
        {
            ErrorText = string.Empty;
            await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information, message);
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
            var initializationVersion = ++_initializationVersion;
            var requestedGuid = ProjectGuid;
            ErrorText = string.Empty;

            if (!string.IsNullOrWhiteSpace(ProjectGuid) && !string.IsNullOrWhiteSpace(UserToken))
            {
                var remoteResp = await _flowBloxWebApiService.Value.GetProjectAsync(
                    new FbProjectRequest { Guid = ProjectGuid },
                    UserToken);
                if (initializationVersion != _initializationVersion || ProjectGuid != requestedGuid)
                    return;

                if (remoteResp.Success && remoteResp.ResultObject != null)
                {
                    var remote = remoteResp.ResultObject;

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
                    ShowMissingProjectHint();
                }
                else if (!remoteResp.Success)
                {
                    await ShowErrorAsync(ApiErrorMessageHelper.BuildErrorMessage(remoteResp.ErrorMessage));
                }
            }

            // Fallback: local project defaults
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
                        typeof(Shared.Resources.ProjectPublishTexts)));

                return;
            }

            try
            {
                if (string.IsNullOrWhiteSpace(ProjectName) || string.IsNullOrWhiteSpace(ProjectDescription))
                {
                    await ShowErrorAsync(FlowBloxResourceUtil.GetLocalizedString(
                        "Error_NameDescriptionRequired", typeof(Shared.Resources.ProjectPublishTexts)));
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
                                FlowBloxResourceUtil.GetLocalizedString("Error_CreateFailed", typeof(Shared.Resources.ProjectPublishTexts)),
                                create?.ErrorMessage));

                        return;
                    }

                    ProjectGuid = create.ProjectGuid;
                    _project.ProjectSpaceGuid = ProjectGuid;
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
                                FlowBloxResourceUtil.GetLocalizedString("Error_UpdateFailed", typeof(Shared.Resources.ProjectPublishTexts)),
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
                        FlowBloxResourceUtil.GetLocalizedString("Error_UploadFailed", typeof(Shared.Resources.ProjectPublishTexts)),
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
                        FlowBloxResourceUtil.GetLocalizedString("Error_RefreshMetadataFailed", typeof(Shared.Resources.ProjectPublishTexts)),
                        remoteResp.ErrorMessage));

                    return;
                }

                await ShowNotificationAsync(
                    FlowBloxResourceUtil.GetLocalizedString("Message_SaveSuccessful", typeof(Shared.Resources.ProjectPublishTexts)));

                _complete?.Invoke(true);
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
                FlowBloxResourceUtil.GetLocalizedString("Hint_ProjectNotFound", typeof(Shared.Resources.ProjectPublishTexts)),
                ProjectGuid,
                FlowBloxResourceUtil.GetLocalizedString("Tab_CreateNewProject", typeof(Shared.Resources.ProjectPublishTexts)));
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
                typeof(Shared.Resources.ProjectPublishTexts));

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

using FlowBlox.Core.Constants;
using FlowBlox.Core.Authentication;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels.PSProjects;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace FlowBlox.UICore.ViewModels
{
    public abstract class PSProjectsViewModelBase : INotifyPropertyChanged
    {
        private readonly DialogMessages _messages = new(typeof(Shared.Resources.ProjectSpaceTexts), "Title");

        private FbProjectClassification? _classificationFilter;
        public FbProjectClassification? ClassificationFilter
        {
            get => _classificationFilter;
            set
            {
                if (_classificationFilter == value)
                    return;
                _classificationFilter = value;
                OnPropertyChanged();
                ExecuteSearch();
            }
        }

        private string _searchText;
        private bool _isMine;
        private bool _isDeletingProject;
        private bool _loadRemoteData = true;

        private FbProjectResult _selectedProject;
        private List<FbProjectResult> _searchResults;
        private readonly ProjectSpaceUserNameCache _creatorNameCache = new();
        private IReadOnlyDictionary<int, string> _creatorNames = new Dictionary<int, string>();

        public IReadOnlyDictionary<int, string> CreatorNames => _creatorNames;

        private FbProjectVersionResult _selectedVersion;

        public RelayCommand CloseCommand { get; }
        public RelayCommand SearchCommand { get; }
        public RelayCommand OpenProjectCommand { get; }
        public RelayCommand OpenVersionCommand { get; }
        public RelayCommand EditProjectCommand { get; }
        public RelayCommand DeleteProjectCommand { get; }

        public RelayCommand LoginCommand { get; }
        public RelayCommand RegisterCommand { get; }
        public RelayCommand LogoutCommand { get; }
        public RelayCommand EditUserPropertiesCommand { get; }

        public RelayCommand CreateVersionCommand { get; }
        public RelayCommand EditVersionCommand { get; }
        public RelayCommand DownloadVersionCommand { get; }
        public RelayCommand RefreshVersionsCommand { get; }
        public RelayCommand CopyToClipboardCommand { get; }

        public string SearchText
        {
            get => _searchText;
            set { _searchText = value; OnPropertyChanged(); }
        }

        public bool IsMine
        {
            get => _isMine;
            set
            {
                if (_isMine == value)
                    return;

                _isMine = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanEditProject));
                OnPropertyChanged(nameof(CanDeleteProject));
                OnPropertyChanged(nameof(CanManageVersions));
                ExecuteSearch();
            }
        }

        public List<FbProjectResult> SearchResults
        {
            get => _searchResults;
            set
            {
                _searchResults = value?
                    .OrderByDescending(project => ProjectSpaceRelevance.GetScore(project.DownloadCount, project.Relevance))
                    .ToList();
                _creatorNames = new Dictionary<int, string>();
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasSearchResults));
                OnPropertyChanged(nameof(CreatorNames));
            }
        }

        public bool HasSearchResults => SearchResults?.Count > 0;

        public FbProjectResult SelectedProject
        {
            get => _selectedProject;
            set
            {
                if (_selectedProject == value)
                    return;

                _selectedProject = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(IsProjectSelected));
                OnPropertyChanged(nameof(HasSubFlows));
                OnPropertyChanged(nameof(CanEditProject));
                OnPropertyChanged(nameof(CanDeleteProject));

                // Versions are part of project DTO now.
                OnPropertyChanged(nameof(ProjectVersions));
                SelectedVersion = null;

                OnPropertyChanged(nameof(CanManageVersions));
                OnPropertyChanged(nameof(CanEditSelectedVersion));
                OnPropertyChanged(nameof(CanDownloadSelectedVersion));
                OnPropertyChanged(nameof(CanOpenVersion));
            }
        }

        public bool IsProjectSelected => SelectedProject != null;
        public bool HasSubFlows => SelectedProject?.SubFlowGuids?.Count > 0;
        public string SubFlowsTitle => SubFlows.SubFlowNodeViewModel.Text("Title");

        public List<FbProjectVersionResult> ProjectVersions
        {
            get
            {
                if (SelectedProject?.Versions == null)
                    return new List<FbProjectVersionResult>();

                return SelectedProject.Versions;
            }
        }

        public FbProjectVersionResult SelectedVersion
        {
            get => _selectedVersion;
            set
            {
                if (_selectedVersion == value)
                    return;

                _selectedVersion = value;

                OnPropertyChanged();
                OnPropertyChanged(nameof(IsVersionSelected));
                OnPropertyChanged(nameof(CanEditSelectedVersion));
                OnPropertyChanged(nameof(CanDownloadSelectedVersion));
                OnPropertyChanged(nameof(CanOpenVersion));
            }
        }

        public bool IsVersionSelected => SelectedVersion != null;

        public bool CanManageVersions => IsProjectSelected && IsMine && ActiveUser != null && !string.IsNullOrWhiteSpace(UserToken);
        public bool CanEditSelectedVersion => CanManageVersions && IsVersionSelected;
        public bool CanDownloadSelectedVersion => IsProjectSelected && IsVersionSelected;
        public bool CanOpenVersion => IsProjectSelected && IsVersionSelected;

        public FbUserData ActiveUser
        {
            get => FlowBloxAccountManager.Instance.GetActiveUser(ApiUrl);
            set
            {
                FlowBloxAccountManager.Instance.SetActiveUser(ApiUrl, value);
                OnPropertyChanged(nameof(ActiveUser));
                OnPropertyChanged(nameof(CanDeleteProject));
                OnPropertyChanged(nameof(CanLogin));
                OnPropertyChanged(nameof(CanLogout));
                OnPropertyChanged(nameof(CanToggleMyProjects));
                OnPropertyChanged(nameof(CanEditUserProperties));
                OnPropertyChanged(nameof(CanManageVersions));
            }
        }

        public string UserToken
        {
            get => FlowBloxAccountManager.Instance.GetUserToken(ApiUrl);
            set
            {
                FlowBloxAccountManager.Instance.SetUserToken(ApiUrl, value);
                OnPropertyChanged(nameof(UserToken));
                OnPropertyChanged(nameof(CanDeleteProject));
                OnPropertyChanged(nameof(CanEditUserProperties));
                OnPropertyChanged(nameof(CanManageVersions));
            }
        }

        private FbApiMetadata _apiMetadata;
        public FbApiMetadata ApiMetadata
        {
            get => _apiMetadata;
            private set
            {
                if (ReferenceEquals(_apiMetadata, value))
                    return;

                _apiMetadata = value;
                OnPropertyChanged(nameof(ApiMetadata));
                OnPropertyChanged(nameof(CanLogin));
                OnPropertyChanged(nameof(CanRegister));
                OnPropertyChanged(nameof(CanLogout));
                OnPropertyChanged(nameof(CanToggleMyProjects));
            }
        }

        public bool CanLogin => ApiMetadata?.Capabilities?.CanLogin == true && ActiveUser == null;
        public bool CanRegister => ApiMetadata?.Capabilities?.CanRegister == true;
        public bool CanLogout => ApiMetadata?.Capabilities?.CanLogin == true && ActiveUser != null;
        public bool CanToggleMyProjects => ApiMetadata?.Capabilities?.CanLogin == true && ActiveUser != null;
        public bool CanEditUserProperties => ApiMetadata?.Capabilities?.CanLogin == true && ActiveUser != null && !string.IsNullOrWhiteSpace(UserToken);

        public bool CanEditProject(object arg) => IsProjectSelected && IsMine;

        private bool IsSelectedProjectDeletable => CanManageVersions
            && SelectedProject.Versions != null
            && SelectedProject.Versions.Count == 0
            && Guid.TryParse(SelectedProject.Guid, out _);

        public bool CanDeleteProject => !_isDeletingProject && IsSelectedProjectDeletable;

        private static string ApiUrl => FlowBloxOptions.GetOptionInstance()
            .OptionCollection[OptionsConstants.ApiProjectServiceBaseUrl]
            .Value;

        private readonly Lazy<FlowBloxWebApiService> _flowBloxWebApiService = new Lazy<FlowBloxWebApiService>(() =>
        {
            return new FlowBloxWebApiService(ApiUrl);
        });

        protected PSProjectsViewModelBase()
        {
            SearchResults = new List<FbProjectResult>();

            CloseCommand = new RelayCommand(RequestClose);
            SearchCommand = new RelayCommand(ExecuteSearch);
            OpenProjectCommand = new RelayCommand(OpenSelectedProject, _ => IsProjectSelected);
            OpenVersionCommand = new RelayCommand(_ => OpenSelectedVersion(), _ => CanOpenVersion);
            EditProjectCommand = new RelayCommand(EditSelectedProject, CanEditProject);
            DeleteProjectCommand = new RelayCommand(async () => await DeleteSelectedProjectAsync(), () => CanDeleteProject);

            LoginCommand = new RelayCommand(ExecuteLogin);
            RegisterCommand = new RelayCommand(async () =>
                await FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IAccountDialogs>().RegisterAsync(ApiUrl));

            LogoutCommand = new RelayCommand(() =>
            {
                ActiveUser = null;
                UserToken = null;

                if (IsMine)
                    IsMine = false;
                else
                    ExecuteSearch();
            });

            EditUserPropertiesCommand = new RelayCommand(_ => ExecuteEditUserProperties(), _ => CanEditUserProperties);

            CreateVersionCommand = new RelayCommand(_ => ExecuteCreateStableVersion(), _ => CanManageVersions);
            EditVersionCommand = new RelayCommand(_ => ExecuteEditVersionMetadata(), _ => CanEditSelectedVersion);
            DownloadVersionCommand = new RelayCommand(async _ => await ExecuteDownloadVersionAsync(), _ => CanDownloadSelectedVersion);
            RefreshVersionsCommand = new RelayCommand(async _ => await RefreshVersionsAsync(), _ => CanManageVersions);

            CopyToClipboardCommand = new RelayCommand(
                arg => CopyToClipboard(arg as string),
                arg => !string.IsNullOrWhiteSpace(arg as string));
        }

        protected PSProjectsViewModelBase(bool loadRemoteData) : this()
        {
            _loadRemoteData = loadRemoteData;

            if (!loadRemoteData)
                return;

            ExecuteSearch();
            _ = LoadApiMetadataAsync();
        }

        private async void CopyToClipboard(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return;
            try
            {
                await CopyTextAsync(value);
            }
            catch (Exception exception)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, ApiErrorMessageHelper.BuildErrorMessage(
                    FlowBloxResourceUtil.GetLocalizedString("Error_CopyToClipboardFailed", typeof(Shared.Resources.ProjectSpaceTexts)), exception.Message));
            }
        }

        private async Task LoadApiMetadataAsync()
        {
            ApiMetadata = await ApiMetadataHelper.LoadApiMetadataAsync(_flowBloxWebApiService.Value);
        }

        private async void ExecuteLogin()
        {
            var result = await FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IAccountDialogs>().LoginAsync(ApiUrl);
            if (result == null)
                return;
            ActiveUser = result.User;
            UserToken = result.Token;
            ExecuteSearch();
        }

        private async void ExecuteEditUserProperties()
        {
            if (!CanEditUserProperties)
                return;
            await FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IAccountDialogs>()
                .EditUserAsync(_flowBloxWebApiService.Value, UserToken, ActiveUser);
            OnPropertyChanged(nameof(ActiveUser));
        }

        private async void ExecuteSearch()
        {
            if (!_loadRemoteData)
                return;

            var token = IsMine ? UserToken : "";
            var endpoint = _flowBloxWebApiService.Value.BaseUrl;

            var resp = await _flowBloxWebApiService.Value.GetProjectsAsync(
                userToken: token,
                mine: IsMine,
                searchForName: SearchText ?? "",
                classification: ClassificationFilter);

            if (!resp.Success)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                        ApiErrorMessageHelper.BuildErrorMessage(
                            FlowBloxResourceUtil.GetLocalizedString("Error_SearchProjectsFailed", typeof(Shared.Resources.ProjectPublishTexts)),
                            resp.ErrorMessage));

                return;
            }

            if (resp.ResultObject != null)
            {
                SearchResults = resp.ResultObject;
                SelectedProject = null;
                _ = LoadCreatorNamesAsync(SearchResults, endpoint);
            }
        }

        private async Task LoadCreatorNamesAsync(List<FbProjectResult> projects, string endpoint)
        {
            var names = new Dictionary<int, string>();
            var userIds = projects
                .Where(project => project.CreatedBy.HasValue)
                .Select(project => project.CreatedBy.Value)
                .Distinct();
            foreach (var userId in userIds)
            {
                var name = await _creatorNameCache.GetDisplayNameAsync(endpoint, userId);
                if (!ReferenceEquals(SearchResults, projects)
                    || FlowBloxApiUrlNomalizer.Normalize(endpoint) != FlowBloxApiUrlNomalizer.Normalize(ApiUrl))
                {
                    return;
                }
                if (!string.IsNullOrWhiteSpace(name))
                {
                    names[userId] = name;
                    _creatorNames = new Dictionary<int, string>(names);
                    OnPropertyChanged(nameof(CreatorNames));
                }
            }
        }

        private void OpenSelectedProject(object obj)
        {
            OpenSelectedProject();
        }

        private void OpenSelectedProject()
        {
            if (IsProjectSelected)
                Complete(new PSProjectSelection(SelectedProject));
        }

        private void OpenSelectedVersion()
        {
            if (IsProjectSelected && IsVersionSelected)
                Complete(new PSProjectSelection(SelectedProject, SelectedVersion));
        }

        private async void EditSelectedProject(object obj)
        {
            if (!IsProjectSelected || !IsMine)
                return;
            var dialogs = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IProjectSpaceDialogs>();
            if (await dialogs.EditMetadataAsync(_flowBloxWebApiService.Value, UserToken, SelectedProject))
            {
                OnPropertyChanged(nameof(SelectedProject));
                OnPropertyChanged(nameof(SearchResults));
            }
        }

        private async Task DeleteSelectedProjectAsync()
        {
            if (!CanDeleteProject)
                return;

            var project = SelectedProject;
            var token = UserToken;
            _isDeletingProject = true;
            NotifyDeleteProjectAvailabilityChanged();
            try
            {
                var confirmed = await _messages.QuestionAsync(
                    FlowBloxResourceUtil.GetLocalizedString("Confirm_DeleteProject_Title", typeof(Shared.Resources.ProjectSpaceTexts)),
                    string.Format(
                        FlowBloxResourceUtil.GetLocalizedString("Confirm_DeleteProject_Message", typeof(Shared.Resources.ProjectSpaceTexts)),
                        project.Name),
                    FlowBloxResourceUtil.GetLocalizedString("Button_DeleteProject", typeof(Shared.Resources.ProjectSpaceTexts)),
                    FlowBloxResourceUtil.GetLocalizedString("Button_CancelDeleteProject", typeof(Shared.Resources.ProjectSpaceTexts)));
                if (confirmed != true || !IsSelectedProjectDeletable ||
                    !ReferenceEquals(SelectedProject, project) || UserToken != token)
                    return;

                var response = await _flowBloxWebApiService.Value.DeleteProjectAsync(
                    token,
                    new FbProjectDeleteRequest { ProjectGuid = project.Guid });
                if (!response.Success)
                {
                    if (response.ErrorCode == "PROJECT_HAS_STABLE_VERSIONS")
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Warning,
                            FlowBloxResourceUtil.GetLocalizedString("Warning_ProjectHasStableVersions", typeof(Shared.Resources.ProjectSpaceTexts)));
                        if (ReferenceEquals(SelectedProject, project))
                            await RefreshVersionsAsync();
                    }
                    else
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                            ApiErrorMessageHelper.BuildErrorMessage(
                                FlowBloxResourceUtil.GetLocalizedString("Error_DeleteProjectFailed", typeof(Shared.Resources.ProjectSpaceTexts)),
                                response.ErrorMessage));
                    }
                    return;
                }

                if (ReferenceEquals(SelectedProject, project))
                    SelectedProject = null;
                SearchResults = SearchResults.Where(item => item.Guid != project.Guid).ToList();
            }
            catch (Exception exception)
            {
                FlowBloxLogManager.Instance.GetLogger().Error("Failed to delete Project Space project.", exception);
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_DeleteProjectFailed", typeof(Shared.Resources.ProjectSpaceTexts)),
                        exception.Message));
            }
            finally
            {
                _isDeletingProject = false;
                NotifyDeleteProjectAvailabilityChanged();
            }
        }

        private void NotifyDeleteProjectAvailabilityChanged()
        {
            OnPropertyChanged(nameof(CanDeleteProject));
            DeleteProjectCommand.Invalidate();
        }

        private async Task RefreshVersionsAsync()
        {
            if (!CanManageVersions || SelectedProject == null)
                return;

            var project = SelectedProject;
            var token = UserToken;
            if (!Guid.TryParse(project.Guid, out var projectGuid))
                return;

            var resp = await _flowBloxWebApiService.Value.GetProjectVersionsAsync(token, projectGuid);
            if (!ReferenceEquals(SelectedProject, project) || UserToken != token)
                return;

            if (!resp.Success)
            {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                        ApiErrorMessageHelper.BuildErrorMessage(
                            FlowBloxResourceUtil.GetLocalizedString("Error_LoadProjectVersionsFailed", typeof(Shared.Resources.ProjectSpaceTexts)),
                            resp.ErrorMessage));

                return;
            }

            project.Versions = resp.ResultObject;
            OnPropertyChanged(nameof(ProjectVersions));
            NotifyDeleteProjectAvailabilityChanged();
            SelectedVersion = null;
        }

        private async void ExecuteCreateStableVersion()
        {
            if (!CanManageVersions || SelectedProject == null)
                return;
            var dialogs = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IProjectSpaceDialogs>();
            if (await dialogs.CreateVersionAsync(_flowBloxWebApiService.Value, UserToken, SelectedProject) != null)
                await RefreshVersionsAsync();
        }

        private async void ExecuteEditVersionMetadata()
        {
            if (!CanEditSelectedVersion || SelectedProject == null || SelectedVersion == null)
                return;
            var dialogs = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IProjectSpaceDialogs>();
            if (await dialogs.EditVersionMetadataAsync(_flowBloxWebApiService.Value, UserToken, SelectedProject, SelectedVersion))
            {
                OnPropertyChanged(nameof(ProjectVersions));
                OnPropertyChanged(nameof(SelectedVersion));
            }
        }

        private async Task ExecuteDownloadVersionAsync()
        {
            if (!IsProjectSelected || !IsVersionSelected || SelectedProject == null || SelectedVersion == null)
                return;

            if (!Guid.TryParse(SelectedProject.Guid, out var projectGuid))
                return;

            var token = !string.IsNullOrWhiteSpace(UserToken) ? UserToken : "";

            var resp = await _flowBloxWebApiService.Value.GetProjectVersionContentAsync(token, projectGuid, SelectedVersion.VersionNumber);
            if (!resp.Success || string.IsNullOrWhiteSpace(resp.ResultObject))
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_DownloadProjectVersionFailed", typeof(Shared.Resources.ProjectSpaceTexts)),
                        resp.ErrorMessage));

                return;
            }

            try
            {
                var bytes = Convert.FromBase64String(resp.ResultObject);
                if (!await SaveDownloadAsync($"{SelectedProject.Name}_v{SelectedVersion.VersionNumber}.zip", bytes))
                    return;

                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information,
                    FlowBloxResourceUtil.GetLocalizedString("Message_ProjectVersionDownloaded", typeof(Shared.Resources.ProjectSpaceTexts)));
            }
            catch (Exception ex)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_DownloadProjectVersionFailed", typeof(Shared.Resources.ProjectSpaceTexts)),
                        ex.Message));
            }
        }

        protected abstract void RequestClose();
        protected abstract void Complete(PSProjectSelection selection);
        protected abstract Task CopyTextAsync(string text);
        protected abstract Task<bool> SaveDownloadAsync(string fileName, byte[] bytes);

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            foreach (var command in new[]
            {
                OpenProjectCommand, OpenVersionCommand, EditProjectCommand, DeleteProjectCommand,
                LoginCommand, RegisterCommand, LogoutCommand, EditUserPropertiesCommand,
                CreateVersionCommand, EditVersionCommand, DownloadVersionCommand, RefreshVersionsCommand
            })
                command?.Invalidate();
        }
    }
}

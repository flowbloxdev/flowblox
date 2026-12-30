using RelayCommand = FlowBlox.UICore.Shared.Commands.RelayCommand;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Enums;
using FlowBlox.Core.Constants;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Runtime.CompilerServices;

using System.Windows.Input;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Validation;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;

using FlowBlox.UICore.Utilities;



namespace FlowBlox.UICore.ViewModels
{
    public class ManageUserExtensionsViewModel : INotifyPropertyChanged
    {
        private readonly Func<Task<string>> _selectArchive;
        private readonly Func<string, byte[], Task<bool>> _saveArchive;
        private readonly DialogMessages _messages = new(typeof(Shared.Resources.ManageUserExtensionsTexts), "Title");
        private object _selectedItem;
        private string _userToken;
        private string _userName;
        private bool _isBusy;

        private Lazy<FlowBloxWebApiService> _flowBloxWebApiService = new Lazy<FlowBloxWebApiService>(() =>
        {
            var webApiServiceUrl = FlowBloxOptions.GetOptionInstance().OptionCollection[OptionsConstants.ApiExtensionServiceBaseUrl].Value;
            return new FlowBloxWebApiService(webApiServiceUrl);
        });

        public ObservableCollection<FbExtensionResult> Extensions { get; set; }

        public ICommand CreateExtensionCommand { get; }
        public ICommand DeleteExtensionCommand { get; }
        public ICommand CreateVersionCommand { get; }
        public ICommand DeleteVersionCommand { get; }
        public ICommand BrowseArchiveCommand { get; }
        public ICommand SaveChangesCommand { get; }
        public ICommand PublishVersionCommand { get; }
        public ICommand ClearVersionFileCommand { get; }
        public ICommand DownloadVersionFileCommand { get; }

        public event PropertyChangedEventHandler PropertyChanged;

        public ManageUserExtensionsViewModel(
            Func<Task<string>> selectArchive,
            Func<string, byte[], Task<bool>> saveArchive,
            string userToken,
            FbUserData userData) : this()
        {
            _userToken = userToken;
            _userName = userData.UserName;
            _selectArchive = selectArchive;
            _saveArchive = saveArchive;

            UpdateExtensionsAndVersions(userData.UserName);
        }

        public ManageUserExtensionsViewModel()
        {
            CreateExtensionCommand = new RelayCommand(CreateExtension);
            DeleteExtensionCommand = new RelayCommand(DeleteExtension, CanDeleteExtension);
            CreateVersionCommand = new RelayCommand(CreateVersion, CanCreateVersion);
            DeleteVersionCommand = new RelayCommand(DeleteVersion, CanDeleteVersion);
            BrowseArchiveCommand = new RelayCommand(BrowseArchive);
            ClearVersionFileCommand = new RelayCommand(ClearVersionFile, CanClearVersionFile);
            DownloadVersionFileCommand = new RelayCommand(DownloadVersionFile, CanDownloadVersionFile);
            SaveChangesCommand = new RelayCommand(SaveChanges, CanSaveChanges);
            PublishVersionCommand = new RelayCommand(PublishVersion, CanPublishVersion);
            

            Extensions = new ObservableCollection<FbExtensionResult>();
        }

        public object SelectedItem
        {
            get => _selectedItem;
            set
            {
                if (_selectedItem is INotifyPropertyChanged previous)
                    previous.PropertyChanged -= OnSelectedPropertyChanged;
                _selectedItem = value;
                if (_selectedItem is INotifyPropertyChanged current)
                    current.PropertyChanged += OnSelectedPropertyChanged;
                OnPropertyChanged(nameof(IsExtensionSelected));
                OnPropertyChanged(nameof(IsVersionSelected));

                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSaveChanges));
                OnPropertyChanged(nameof(CanPublishVersion));
                OnPropertyChanged(nameof(SelectedExtension));
                OnPropertyChanged(nameof(SelectedVersion));

                ((RelayCommand)DeleteExtensionCommand).Invalidate();
                ((RelayCommand)CreateVersionCommand).Invalidate();
                ((RelayCommand)DeleteVersionCommand).Invalidate();
                ((RelayCommand)SaveChangesCommand).Invalidate();
                ((RelayCommand)PublishVersionCommand).Invalidate();
            }
        }

        public FbExtensionResult SelectedExtension => _selectedItem as FbExtensionResult;

        public FbVersionResult SelectedVersion => _selectedItem as FbVersionResult;

        private ExtensionContentValidator _validator = new ExtensionContentValidator();

        public bool IsExtensionSelected => SelectedItem is FbExtensionResult;

        public bool IsVersionSelected => SelectedItem is FbVersionResult;
        public bool IsBusy
        {
            get => _isBusy;
            set
            {
                if (_isBusy == value)
                    return;

                _isBusy = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(CanSaveChanges));
                ((RelayCommand)SaveChangesCommand).Invalidate();
            }
        }

        public bool CanSaveChanges() => !IsBusy && (SelectedExtension?.IsDirty == true || SelectedVersion?.IsDirty == true);

        private readonly Dictionary<(Guid ExtensionGuid, string Version), bool> _hasVersionContentCache = new Dictionary<(Guid ExtensionGuid, string Version), bool>();
        private bool HasVersionContent(Guid extensionGuid, string version)
        {
            var key = (extensionGuid, version ?? string.Empty);

            if (_hasVersionContentCache.TryGetValue(key, out var cached))
                return cached;

            _hasVersionContentCache[key] = false;
            _ = RefreshHasVersionContentAsync(key);
            return false;
        }

        private readonly HashSet<(Guid ExtensionGuid, string Version)> _hasVersionContentRefreshing = new HashSet<(Guid ExtensionGuid, string Version)>();
        private async Task RefreshHasVersionContentAsync((Guid ExtensionGuid, string Version) key)
        {
            if (_hasVersionContentRefreshing.Contains(key))
                return;

            _hasVersionContentRefreshing.Add(key);

            try
            {
                var resp = await _flowBloxWebApiService.Value.HasVersionContentAsync(key.ExtensionGuid, key.Version);
                if (resp.Success)
                    _hasVersionContentCache[key] = resp.ResultObject;
                else
                {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, ApiErrorMessageHelper.BuildErrorMessage(resp.ErrorMessage));
                    _hasVersionContentCache[key] = false;
                }
            }
            finally
            {
                _hasVersionContentRefreshing.Remove(key);
                InvalidateCommands();
            }
        }

        private void InvalidateHasVersionContentCache(Guid extensionGuid, string version)
        {
            var key = (extensionGuid, version);
            _hasVersionContentCache.Remove(key);
        }

        public bool CanPublishVersion()
        {
            if (IsBusy || SelectedVersion == null)
                return false;

            // Eine bereits veröffentlichte Version kann nicht erneut veröffentlich werden
            if (SelectedVersion.Released)
                return false;

            // Wenn Änderungen ausstehen kann die Version nicht veröffentlicht werden
            if (SelectedVersion?.IsDirty == true)
                return false;

            if (!_versionToExtension.TryGetValue(SelectedVersion, out var extension))
                return false;

            // Die Version muss aktuell einen Inhalt besitzen, damit sie veröffentlicht werden kann.
            if (!HasVersionContent(extension.Guid, SelectedVersion.Version))
                return false;

            return true;
        }

        private readonly Dictionary<FbVersionResult, FbExtensionResult> _versionToExtension = new Dictionary<FbVersionResult, FbExtensionResult>();
        private async void UpdateExtensionsAndVersions(string userName)
        {
            var resp = await _flowBloxWebApiService.Value.GetExtensionsAsync(_userToken, searchForUsername: userName);

            Extensions.Clear();
            _versionToExtension.Clear();

            if (!resp.Success)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_LoadExtensionsFailed", typeof(Shared.Resources.ManageUserExtensionsTexts)),
                        resp.ErrorMessage));

                return;
            }


            var extensions = resp.ResultObject;
            if (extensions == null)
                return;

            foreach (var extension in extensions)
            {
                Extensions.Add(extension);
                extension.IsDirty = false;

                foreach (var version in extension.Versions)
                {
                    _versionToExtension.TryAdd(version, extension);
                    version.IsDirty = false;
                }
            }
        }


        private async void CreateExtension()
        {
            var native = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IExtensionDialogs>();
            if (native != null)
            {
                if (await native.CreateAsync(_userToken))
                    UpdateExtensionsAndVersions(_userName);
                return;
            }

        }

        private async void DeleteExtension()
        {
            if (SelectedItem is FbExtensionResult extension)
            {
                var request = new FbDeleteExtensionRequest
                {
                    ExtensionGuid = extension.Guid
                };

                var response = await _flowBloxWebApiService.Value.DeleteExtensionAsync(_userToken, request);
                if (response.Success)
                {
                    UpdateExtensionsAndVersions(_userName);
                }
                else
                {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                        ApiErrorMessageHelper.BuildErrorMessage(response.ErrorMessage));
                }
            }
        }

        private bool CanDeleteExtension() => IsExtensionSelected && !SelectedExtension.Versions.Any(x => x.Released);

        private async void CreateVersion()
        {
            if (SelectedItem is FbExtensionResult extension)
            {
                var native = FlowBlox.Core.DependencyInjection.FlowBloxServiceLocator.Instance.GetService<Shared.Interfaces.IExtensionDialogs>();
                if (native != null)
                {
                    if (await native.CreateVersionAsync(_userToken, extension))
                        UpdateExtensionsAndVersions(_userName);
                    return;
                }

            }
        }

        private bool CanCreateVersion() => IsExtensionSelected;

        private async void DeleteVersion()
        {
            if (SelectedVersion != null)
            {
                if (!_versionToExtension.TryGetValue(SelectedVersion, out var extension))
                {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                        ApiErrorMessageHelper.BuildErrorMessage(
                            FlowBloxResourceUtil.GetLocalizedString("Message_ExtensionNotResolvable", typeof(Shared.Resources.ManageUserExtensionsTexts))));

                    return;
                }

                var request = new FbDeleteExtensionVersionRequest
                {
                    ExtensionGuid = extension.Guid,
                    VersionNumber = SelectedVersion.Version
                };

                var response = await _flowBloxWebApiService.Value.DeleteExtensionVersionAsync(_userToken, request);
                if (response.Success)
                {
                    UpdateExtensionsAndVersions(_userName);
                }
                else
                {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                        ApiErrorMessageHelper.BuildErrorMessage(response.ErrorMessage));

                }
            }
        }

        private bool CanDeleteVersion() => IsVersionSelected && !SelectedVersion.Released;

        private async void BrowseArchive()
        {
            if (this.SelectedVersion != null)
            {
                var path = await _selectArchive();
                if (!string.IsNullOrEmpty(path))
                {
                    SelectedVersion.ArchivePath = path;
                    await TryUpdateSelectedVersionMetadataAsync();
                }
            }
        }

        private async void SaveChanges()
        {
            try
            {
                IsBusy = true;

                if (SelectedExtension?.IsDirty == true)
                {
                    var request = new FbExtensionChangeRequest
                    {
                        ExtensionGuid = SelectedExtension.Guid.ToString(),
                        Description = SelectedExtension.Description,
                        Active = SelectedExtension.Active
                    };

                    var response = await _flowBloxWebApiService.Value.UpdateExtensionAsync(_userToken, request);

                    if (response.Success)
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information,
                            FlowBloxResourceUtil.GetLocalizedString("Message_SaveChangesSuccessful", typeof(Shared.Resources.ManageUserExtensionsTexts)));

                        SelectedExtension.IsDirty = false;
                    }
                    else
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                            ApiErrorMessageHelper.BuildErrorMessage(response.ErrorMessage));
                    }
                }

                if (SelectedVersion?.IsDirty == true)
                {
                    if (!_versionToExtension.TryGetValue(SelectedVersion, out var extension))
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                            FlowBloxResourceUtil.GetLocalizedString("Message_ExtensionNotResolvable", typeof(Shared.Resources.ManageUserExtensionsTexts)));

                        return;
                    }

                    var changeRequest = new FbExtensionVersionChangeRequest
                    {
                        ExtensionGuid = extension.Guid.ToString(),
                        Version = SelectedVersion.Version,
                        Changes = SelectedVersion.Changes,
                        Content = SelectedVersion.ArchiveContent,
                        RuntimeVersion = SelectedVersion.RuntimeVersion,
                        Dependencies = SelectedVersion.Dependencies?.ToList(),
                        Active = SelectedVersion.Active,
                        BackwardsCompatible = SelectedVersion.BackwardsCompatible
                    };

                    if (SelectedVersion.ArchiveContent != null)
                    {
                        if (await IsExtensionContentValid(extension) == false)
                            return;

                        changeRequest.Content = SelectedVersion.ArchiveContent;
                    }

                    var response = await _flowBloxWebApiService.Value.UpdateExtensionVersionAsync(_userToken, changeRequest);

                    if (response.Success)
                    {
                        SelectedVersion.IsDirty = false;
                        SelectedVersion.ArchivePath = null;

                        InvalidateHasVersionContentCache(extension.Guid, SelectedVersion.Version);

                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information,
                            FlowBloxResourceUtil.GetLocalizedString("Message_SaveChangesSuccessful", typeof(Shared.Resources.ManageUserExtensionsTexts)));
                    }
                    else
                    {
                        await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                            ApiErrorMessageHelper.BuildErrorMessage(response.ErrorMessage));
                    }
                }
            }
            finally
            {
                IsBusy = false;
            }
        }

        public async Task<bool> IsExtensionContentValid(FbExtensionResult extension)
        {
            if (SelectedVersion.ArchiveContent == null)
                return false;

            var result = await _validator.ValidateAsync(SelectedVersion.ArchiveContent, extension.Name, SelectedVersion.Version);
            if (result != ValidationResult.Success)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, result.ErrorMessage);
                return false;
            }

            return true;
        }

        private async Task TryUpdateSelectedVersionMetadataAsync()
        {
            if (SelectedVersion == null || SelectedVersion.ArchiveContent == null)
                return;

            if (!_versionToExtension.TryGetValue(SelectedVersion, out var extension))
                return;

            var metadata = ExtensionContentMetadataExtractor.GetMetadataFromDepsJson(SelectedVersion.ArchiveContent, extension.Name);
            if (metadata == null)
                return;

            var versionDependencies = new List<FbVersionDependency>();
            foreach (var resolvedDependency in metadata.Dependencies)
            {
                var extResp = await _flowBloxWebApiService.Value.GetExtensionAsync(
                    new FbExtensionRequest
                    {
                        Name = resolvedDependency.Name
                    });

                if (!extResp.Success || extResp.ResultObject == null)
                    return;

                var resolvedExtension = extResp.ResultObject;
                versionDependencies.Add(new FbVersionDependency
                {
                    ExtensionName = resolvedExtension.Name,
                    ExtensionGuid = resolvedExtension.Guid,
                    Version = resolvedDependency.Version
                });
            }

            SelectedVersion.RuntimeVersion = metadata.RuntimeVersion;
            SelectedVersion.Dependencies = versionDependencies;
        }

        private bool CanClearVersionFile() => !string.IsNullOrEmpty(SelectedVersion?.ArchivePath);

        private void ClearVersionFile()
        {
            if (SelectedVersion != null)
                SelectedVersion.ArchivePath = null;
        }
        
        private bool CanDownloadVersionFile()
        {
            if (SelectedVersion == null)
                return false;

            if (!_versionToExtension.TryGetValue(SelectedVersion, out var extension))
                return false;

            return HasVersionContent(extension.Guid, SelectedVersion.Version);
        }

        private async void DownloadVersionFile()
        {
            if (SelectedVersion == null)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, FlowBloxResourceUtil.GetLocalizedString("Error_NoVersionSelected", typeof(Shared.Resources.ManageUserExtensionsTexts)));
                return;
            }

            if (!_versionToExtension.TryGetValue(SelectedVersion, out var extension))
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    FlowBloxResourceUtil.GetLocalizedString("Message_ExtensionNotResolvable", typeof(Shared.Resources.ManageUserExtensionsTexts)));

                return;
            }

            // Retrieving the file content (Base64-encoded) from the web API
            var contentResp = await _flowBloxWebApiService.Value.GetVersionContentAsync(extension.Guid, SelectedVersion.Version);
            if (!contentResp.Success)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_DownloadVersionContentFailed", typeof(Shared.Resources.ManageUserExtensionsTexts)),
                        contentResp.ErrorMessage));

                return;
            }

            var base64Content = contentResp.ResultObject;
            if (string.IsNullOrEmpty(base64Content))
            {
                var msg = FlowBloxResourceUtil.GetLocalizedString(
                    "Error_DownloadVersionContentEmpty",
                    typeof(Shared.Resources.ManageUserExtensionsTexts));

                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, msg);
                return;
            }

            try
            {
                // Base64 decoding of the content
                byte[] fileContent = Convert.FromBase64String(base64Content);

                // Saving the file to the local system
                if (await _saveArchive($"{extension.Name}_{SelectedVersion.Version}.zip", fileContent))
                {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information,
                        FlowBloxResourceUtil.GetLocalizedString("Message_DownloadVersionFileSuccessful", typeof(Shared.Resources.ManageUserExtensionsTexts)));
                }
            }
            catch (FormatException ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Exception(ex);

                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    FlowBloxResourceUtil.GetLocalizedString("Error_InvalidBase64Content", typeof(Shared.Resources.ManageUserExtensionsTexts)));
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Exception(ex);

                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    FlowBloxResourceUtil.GetLocalizedString("Error_SaveFileFailed", typeof(Shared.Resources.ManageUserExtensionsTexts)));
            }
        }

        private async void PublishVersion()
        {
            if (SelectedVersion == null)
                return;

            if (!_versionToExtension.TryGetValue(SelectedVersion, out var extension))
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    FlowBloxResourceUtil.GetLocalizedString("Message_ExtensionNotResolvable", typeof(Shared.Resources.ManageUserExtensionsTexts)));

                return;
            }

            var publishRequest = new FbExtensionVersionChangeRequest
            {
                Version = SelectedVersion.Version,
                ExtensionGuid = extension.Guid.ToString(),
                BackwardsCompatible = SelectedVersion.BackwardsCompatible,
                Active = SelectedVersion.Active,
                Released = true
            };

            var response = await _flowBloxWebApiService.Value.UpdateExtensionVersionAsync(_userToken, publishRequest);

            if (response.Success)
            {
                SelectedVersion.Released = true;
                OnPropertyChanged(nameof(SelectedVersion));
                InvalidateCommands();
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information, FlowBloxResourceUtil.GetLocalizedString("Message_VersionPublished", typeof(Shared.Resources.ManageUserExtensionsTexts)));
            }
            else
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, ApiErrorMessageHelper.BuildErrorMessage(response.ErrorMessage));
            }
        }

        private void OnSelectedPropertyChanged(object sender, PropertyChangedEventArgs e) => InvalidateCommands();

        private void InvalidateCommands()
        {
            foreach (var command in new[]
            {
                CreateExtensionCommand, DeleteExtensionCommand, CreateVersionCommand, DeleteVersionCommand,
                BrowseArchiveCommand, ClearVersionFileCommand, DownloadVersionFileCommand,
                SaveChangesCommand, PublishVersionCommand
            })
                (command as RelayCommand)?.Invalidate();
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            InvalidateCommands();
        }
    }
}

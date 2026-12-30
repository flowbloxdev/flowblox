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
using FlowBlox.UICore.ViewModels.Login;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace FlowBlox.UICore.ViewModels
{
    public class LoginWindowViewModel : INotifyPropertyChanged
    {
        private readonly Action<bool, object> _complete;
        private readonly Func<string, Task> _resetPassword;

        private readonly DialogMessages _messages = new(typeof(Shared.Resources.LoginWindowTexts), "LoginWindow_Title");

        public event PropertyChangedEventHandler PropertyChanged;

        private string _email;
        private string _password;
        private bool _saveUserCredentials;
        private string _selectedApiUrl;

        public ObservableCollection<string> ApiUrls { get; } = new ObservableCollection<string>();

        public bool IsApiUrlSelectionEnabled => ApiUrls.Count > 1;

        public string SelectedApiUrl
        {
            get => _selectedApiUrl;
            set
            {
                if (_selectedApiUrl != value)
                {
                    _selectedApiUrl = value;
                    OnPropertyChanged(nameof(SelectedApiUrl));
                    _ = LoadApiMetadataAsync();
                }
            }
        }

        public string Email
        {
            get => _email;
            set
            {
                _email = value;
                OnPropertyChanged();
            }
        }

        public string Password
        {
            get => _password;
            set
            {
                _password = value;
                OnPropertyChanged();
            }
        }

        public bool SaveUserCredentials
        {
            get => _saveUserCredentials;
            set
            {
                _saveUserCredentials = value;
                OnPropertyChanged();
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
                    OnPropertyChanged(nameof(CanResetPassword));
                }
            }
        }

        public bool CanResetPassword => ApiMetadata?.Capabilities?.CanRequestPasswordReset == true;

        public ICommand ForgotPasswordCommand { get; }
        public ICommand LoginCommand { get; }
        public ICommand CancelCommand { get; }

        public LoginWindowViewModel()
        {
            LoginCommand = new RelayCommand(async () => await LoginAsync());
            CancelCommand = new RelayCommand(() => _complete?.Invoke(false, null));
            ForgotPasswordCommand = new RelayCommand(OpenPasswordResetWindow);
        }

        public LoginWindowViewModel(Action<bool, object> complete, Func<string, Task> resetPassword, string preselectedApiUrl = null) : this()
        {
            _complete = complete;
            _resetPassword = resetPassword;
            LoadApiUrls(preselectedApiUrl);
            LoadStoredLoginDataForSelectedApi();
        }

        private async Task LoadApiMetadataAsync()
        {
            var apiUrl = SelectedApiUrl;
            if (string.IsNullOrWhiteSpace(apiUrl))
                return;
            var webApiService = new FlowBloxWebApiService(apiUrl);
            var metadata = await ApiMetadataHelper.LoadApiMetadataAsync(webApiService);
            if (!string.Equals(apiUrl, SelectedApiUrl, StringComparison.OrdinalIgnoreCase))
                return;
            ApiMetadata = metadata;
            if (ApiMetadata == null)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    FlowBloxResourceUtil.GetLocalizedString("Error_LoadApiMetadataFailed", typeof(Shared.Resources.ExtensionTexts)));
            }
        }

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private async void OpenPasswordResetWindow()
        {
            if (_resetPassword != null)
                await _resetPassword(SelectedApiUrl);
        }

        private void LoadApiUrls(string preselectedApiUrl)
        {
            var options = FlowBloxOptions.GetOptionInstance();

            var projectUrl = options.GetOption(OptionsConstants.ApiProjectServiceBaseUrl)?.Value;
            var extensionUrl = options.GetOption(OptionsConstants.ApiExtensionServiceBaseUrl)?.Value;

            var urls = new[] { projectUrl, extensionUrl }
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => NormalizeApiUrl(u))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            ApiUrls.Clear();
            foreach (var u in urls)
                ApiUrls.Add(u);

            OnPropertyChanged(nameof(IsApiUrlSelectionEnabled));

            var normalizedPreselect = NormalizeApiUrl(preselectedApiUrl);

            if (!string.IsNullOrWhiteSpace(normalizedPreselect) &&
                ApiUrls.Any(u => string.Equals(u, normalizedPreselect, StringComparison.OrdinalIgnoreCase)))
            {
                SelectedApiUrl = ApiUrls.First(u => string.Equals(u, normalizedPreselect, StringComparison.OrdinalIgnoreCase));
            }
            else
            {
                SelectedApiUrl = ApiUrls.FirstOrDefault();
            }
        }

        private void LoadStoredLoginDataForSelectedApi()
        {
            try
            {
                var storedList = FlowBloxLoginDataStorage.LoadLoginDataList();
                if (storedList == null ||
                    storedList.Count == 0 ||
                    string.IsNullOrWhiteSpace(SelectedApiUrl))
                    return;

                var match = storedList.FirstOrDefault(x =>
                    string.Equals(NormalizeApiUrl(x.ApiUrl), NormalizeApiUrl(SelectedApiUrl), StringComparison.OrdinalIgnoreCase));

                if (match != null)
                {
                    Email = match.Username;
                    Password = match.Password;
                    SaveUserCredentials = true;
                }
            }
            catch (Exception ex)
            {
                FlowBloxLogManager.Instance.GetLogger().Error($"Failed to load stored login data: {ex.Message}", ex);
            }
        }

        private async Task LoginAsync()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(SelectedApiUrl))
                {
                    var msg = FlowBloxResourceUtil.GetLocalizedString("Message_Login_NoApiUrlSelected", typeof(Shared.Resources.LoginWindowTexts));
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, msg);
                    return;
                }

                var service = new FlowBloxWebApiService(SelectedApiUrl);

                var tokenResp = await service.LoginAsync(new FbLoginData
                {
                    ApiUrl = SelectedApiUrl,
                    Username = Email,
                    Password = Password
                });

                if (!tokenResp.Success || string.IsNullOrWhiteSpace(tokenResp.ResultObject))
                {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                        ApiErrorMessageHelper.BuildErrorMessage(
                            FlowBloxResourceUtil.GetLocalizedString("Message_Login_InvalidCredentials", typeof(Shared.Resources.LoginWindowTexts)),
                            apiErrorMessage: null));

                    return;
                }

                var token = tokenResp.ResultObject;

                var userDataResp = await service.GetUserInfoAsync(token);
                if (!userDataResp.Success || userDataResp.ResultObject == null)
                {
                    await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                        ApiErrorMessageHelper.BuildErrorMessage(
                            FlowBloxResourceUtil.GetLocalizedString("Message_Login_GetUserDataFailed", typeof(Shared.Resources.LoginWindowTexts)),
                            userDataResp.ErrorMessage));

                    return;
                }

                var userData = userDataResp.ResultObject;

                FlowBloxAccountManager.Instance.SetSession(SelectedApiUrl, userData, token);

                if (SaveUserCredentials)
                {
                    FlowBloxLoginDataStorage.UpsertLoginData(new FbLoginData
                    {
                        ApiUrl = SelectedApiUrl,
                        Username = Email,
                        Password = Password
                    });
                }

                _complete?.Invoke(true, (token, userData));
            }
            catch (Exception ex)
            {
                var msg = FlowBloxResourceUtil.GetLocalizedString("Message_Login_Failed", typeof(Shared.Resources.LoginWindowTexts));
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, msg);
                FlowBloxLogManager.Instance.GetLogger().Error("Account login failed.", ex);
            }
        }

        private static string NormalizeApiUrl(string apiUrl)
        {
            if (string.IsNullOrWhiteSpace(apiUrl))
                return apiUrl;

            var normalized = apiUrl.Trim();
            return normalized.EndsWith("/") ?
                normalized.TrimEnd('/') :
                normalized;
        }
    }
}

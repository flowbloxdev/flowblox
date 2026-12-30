using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Utilities;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using FlowBlox.UICore.Models;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;

namespace FlowBlox.UICore.ViewModels
{
    public class PasswordResetViewModel : INotifyPropertyChanged
    {
        private Action<bool> _complete;
        private string _email;
        private string _captchaCode;
        private ConvertedCaptchaResponse _captchaResponse;
        private string _resetCode;
        private string _newPassword;
        private string _newPasswordRepeat;
        private string _errorText;
        private bool _canGenerateResetCode;
        private bool _canChangePassword;
        private bool _isResetCodeSent;
        private string _apiUrl;
        
        private readonly Lazy<FlowBloxWebApiService> _flowBloxWebApiService;

        public string EmailOrUsername
        {
            get => _email;
            set { _email = value; OnPropertyChanged(nameof(EmailOrUsername)); ValidateInput(); }
        }

        public string CaptchaCode
        {
            get => _captchaCode;
            set { _captchaCode = value; OnPropertyChanged(nameof(CaptchaCode)); ValidateInput(); }
        }

        public string ResetCode
        {
            get => _resetCode;
            set { _resetCode = value; OnPropertyChanged(nameof(ResetCode)); ValidateInput(); }
        }

        public string NewPassword
        {
            get => _newPassword;
            set { _newPassword = value; OnPropertyChanged(nameof(NewPassword)); ValidateInput(); }
        }

        public string NewPasswordRepeat
        {
            get => _newPasswordRepeat;
            set { _newPasswordRepeat = value; OnPropertyChanged(nameof(NewPasswordRepeat)); ValidateInput(); }
        }

        public string ErrorText
        {
            get => _errorText;
            set { _errorText = value; OnPropertyChanged(nameof(ErrorText)); }
        }

        public bool CanGenerateResetCode
        {
            get => _canGenerateResetCode;
            set { _canGenerateResetCode = value; OnPropertyChanged(nameof(CanGenerateResetCode)); }
        }

        public bool CanChangePassword
        {
            get => _canChangePassword;
            set { _canChangePassword = value; OnPropertyChanged(nameof(CanChangePassword)); }
        }

        public bool IsResetCodeSent
        {
            get => _isResetCodeSent;
            set { _isResetCodeSent = value; OnPropertyChanged(nameof(IsResetCodeSent)); }
        }

        public ConvertedCaptchaResponse CaptchaResponse
        {
            get => _captchaResponse;
            set { _captchaResponse = value; OnPropertyChanged(nameof(CaptchaResponse)); ValidateInput(); }
        }


        public ICommand GenerateResetCodeCommand { get; }
        public ICommand ChangePasswordCommand { get; }
        public ICommand CloseCommand { get; }

        private readonly DialogMessages _messages = new(typeof(Shared.Resources.PasswordResetWindowTexts), "Window_Title");

        public event PropertyChangedEventHandler PropertyChanged;

        public PasswordResetViewModel()
        {
            GenerateResetCodeCommand = new RelayCommand(GenerateResetCode, () => CanGenerateResetCode);
            ChangePasswordCommand = new RelayCommand(ChangePassword, () => CanChangePassword);
            CloseCommand = new RelayCommand(() => _complete?.Invoke(false));
        }

        public PasswordResetViewModel(Action<bool> complete, string apiUrl) : this()
        {
            this._apiUrl = apiUrl;
            this._flowBloxWebApiService = new Lazy<FlowBloxWebApiService>(() =>
            {
                return new FlowBloxWebApiService(_apiUrl);
            });
            this._complete = complete;
            LoadCaptcha();
        }

        private void OnPropertyChanged(string propertyName)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        private void ValidateInput()
        {
            ErrorText = string.Empty;
            CanGenerateResetCode = CaptchaResponse != null && !string.IsNullOrEmpty(EmailOrUsername) &&
                                   !string.IsNullOrEmpty(CaptchaCode);

            CanChangePassword = IsResetCodeSent &&
                                !string.IsNullOrEmpty(ResetCode) &&
                                !string.IsNullOrEmpty(NewPassword) &&
                                !string.IsNullOrEmpty(NewPasswordRepeat) &&
                                NewPassword == NewPasswordRepeat;

            ((RelayCommand)GenerateResetCodeCommand).Invalidate();
            ((RelayCommand)ChangePasswordCommand).Invalidate();
        }

        private async void LoadCaptcha()
        {
            var resp = await _flowBloxWebApiService.Value.GetCaptchaAsync();

            if (!resp.Success || resp.ResultObject == null)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_LoadCaptchaFailed", typeof(Shared.Resources.PasswordResetWindowTexts)),
                        resp.ErrorMessage));

                return;
            }

            var result = resp.ResultObject;

            this.CaptchaResponse = new ConvertedCaptchaResponse
            {
                CaptchaId = result.CaptchaId,
                CaptchaImage = Convert.FromBase64String(result.CaptchaImageBase64)
            };
        }


        private async void GenerateResetCode()
        {
            var result = await _flowBloxWebApiService.Value.GeneratePasswordResetCodeAsync(new FbPasswordResetRequest
            {
                EmailOrUsername = EmailOrUsername,
                CaptchaId = CaptchaResponse.CaptchaId,
                CaptchaCode = CaptchaCode
            });

            if (result.Success)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information, FlowBloxResourceUtil.GetLocalizedString("Message_EmailSent", typeof(Shared.Resources.PasswordResetWindowTexts)));
                IsResetCodeSent = true;
                ValidateInput();
            }
            else
            {
                ErrorText = result.ErrorMessage;
                LoadCaptcha();
            }
        }

        private async void ChangePassword()
        {
            var result = await _flowBloxWebApiService.Value.ChangePasswordAsync(new FbChangePasswordRequest
            {
                EmailOrUsername = EmailOrUsername,
                ResetCode = ResetCode,
                NewPassword = NewPassword
            });

            if (result.Success)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Information, FlowBloxResourceUtil.GetLocalizedString("Message_PasswordChanged", typeof(Shared.Resources.PasswordResetWindowTexts)));
                _complete?.Invoke(true);
            }
            else
            {
                ErrorText = result.ErrorMessage;
            }
        }

    }
}

using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Commands;
using FlowBlox.UICore.Shared.Utilities;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Utilities;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;

namespace FlowBlox.UICore.ViewModels
{
    public class CreateExtensionViewModel : INotifyPropertyChanged
    {
        private string _extensionName;
        private string _extensionDescription;
        private string _userToken;
        private Action<bool> _complete;
        private Func<Task<string>> _selectLibrary;
        private readonly DialogMessages _messages = new(typeof(Shared.Resources.CreateExtensionTexts), "Title");

        private readonly Lazy<FlowBloxWebApiService> _flowBloxWebApiService = new Lazy<FlowBloxWebApiService>(() =>
        {
            var webApiServiceUrl = FlowBloxOptions.GetOptionInstance().OptionCollection[OptionsConstants.ApiExtensionServiceBaseUrl].Value;
            return new FlowBloxWebApiService(webApiServiceUrl);
        });

        public string ExtensionName
        {
            get => _extensionName;
            set
            {
                _extensionName = value;
                OnPropertyChanged(nameof(ExtensionName));
                OnPropertyChanged(nameof(CanCreate));
            }
        }

        public string ExtensionDescription
        {
            get => _extensionDescription;
            set
            {
                _extensionDescription = value;
                OnPropertyChanged(nameof(ExtensionDescription));
                OnPropertyChanged(nameof(CanCreate));
            }
        }

        public bool CanCreate =>
            !string.IsNullOrWhiteSpace(ExtensionName) &&
            !string.IsNullOrWhiteSpace(ExtensionDescription);

        public ICommand CreateCommand { get; }
        public ICommand CancelCommand { get; }
        public ICommand ExtractMetadataCommand { get; }

        public CreateExtensionViewModel()
        {
            CreateCommand = new RelayCommand(async () => await CreateAsync());
            CancelCommand = new RelayCommand(Cancel);
            ExtractMetadataCommand = new RelayCommand(async () => await ExtractMetadataAsync());
        }

        public CreateExtensionViewModel(Action<bool> complete, Func<Task<string>> selectLibrary, string userToken) : this()
        {
            _userToken = userToken;
            _complete = complete;
            _selectLibrary = selectLibrary;
        }

        private async Task CreateAsync()
        {
            var request = new FbCreateExtensionRequest
            {
                Name = _extensionName,
                Description = _extensionDescription
            };

            var response = await _flowBloxWebApiService.Value.CreateExtensionAsync(_userToken, request);

            if (response.Success)
            {
                _complete?.Invoke(true);
            }
            else
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error, ApiErrorMessageHelper.BuildErrorMessage(response.ErrorMessage));
            }
        }

        private async Task ExtractMetadataAsync()
        {
            try
            {
                var fileName = await _selectLibrary();
                if (string.IsNullOrWhiteSpace(fileName))
                    return;
                var metadata = LibraryMetadataExtractor.Extract(fileName);

                ExtensionName = metadata.AssemblyName;
                ExtensionDescription = metadata.Description;
            }
            catch (Exception ex)
            {
                await _messages.ShowAsync(FlowBloxMessageBoxTypes.Error,
                    ApiErrorMessageHelper.BuildErrorMessage(
                        FlowBloxResourceUtil.GetLocalizedString("Error_ExtractMetadataFailed", typeof(Shared.Resources.CreateExtensionTexts)),
                        ex.Message));
            }
        }

        private void Cancel()
        {
            _complete?.Invoke(false);
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected virtual void OnPropertyChanged(string propertyName) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}

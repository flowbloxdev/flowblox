using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.Core.Constants;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util;
using FlowBlox.UICore.Shared.Interfaces;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeAccountsAsync(Action<bool, string> check, string directory)
    {
        var image = Convert.ToBase64String(File.ReadAllBytes("FlowBlox.UICore/Resources/Images/FlowBloxLogo.png"));
        await using var server = new AccountApiServer(image);
        var options = FlowBloxOptions.GetOptionInstance();
        var projectApi = options.GetOption(OptionsConstants.ApiProjectServiceBaseUrl);
        var extensionApi = options.GetOption(OptionsConstants.ApiExtensionServiceBaseUrl);
        var credentials = options.GetOption(OptionsConstants.AccountLoginData);
        var previousProjectApi = projectApi.PersistentValue;
        var previousExtensionApi = extensionApi.PersistentValue;
        var previousCredentials = credentials.PersistentValue;
        projectApi.PersistentValue = extensionApi.PersistentValue = server.Endpoint;
        credentials.PersistentValue = "[]";
        try
        {
            var service = FlowBloxServiceLocator.Instance.GetService<IAccountDialogs>();
            var loginResult = service.LoginAsync(server.Endpoint);
            var login = await WaitNativeOwnedAsync<Native.LoginWindow>(_window);
            await WaitNativePropertyAsync(() => login.ViewModel.CanResetPassword);
            InvokeOptionsButton(login.FindControl<Button>("ForgotPasswordButton"));
            var reset = await WaitNativeOwnedAsync<Native.PasswordResetWindow>(login);
            await WaitNativePropertyAsync(() => reset.ViewModel.CaptchaResponse != null);
            reset.FindControl<TextBox>("EmailOrUsernameInput").Text = "synthetic";
            reset.FindControl<TextBox>("CaptchaCodeInput").Text = "synthetic-code";
            await WaitNativePropertyAsync(() => reset.ViewModel.CanGenerateResetCode);
            InvokeOptionsButton(reset.FindControl<Button>("RequestResetButton"));
            var resetMessage = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(reset);
            ClickOptionsButton(resetMessage, "AcceptButton");
            await WaitNativePropertyAsync(() => reset.ViewModel.IsResetCodeSent);
            reset.FindControl<TextBox>("ResetCodeInput").Text = "synthetic-reset";
            reset.FindControl<TextBox>("NewPasswordInput").Text = "synthetic-new-password";
            reset.FindControl<TextBox>("NewPasswordRepeatInput").Text = "mismatch";
            await Task.Delay(25);
            check(IsNativeCentered(reset, login) && !reset.ViewModel.CanChangePassword && reset.FindControl<StackPanel>("ResetFields").IsVisible,
                "Native Login opens owner-centered password reset; requesting a code reveals the next stage and rejects mismatched passwords");
            reset.FindControl<TextBox>("NewPasswordRepeatInput").Text = "synthetic-new-password";
            await WaitNativePropertyAsync(() => reset.ViewModel.CanChangePassword);
            SaveNativeOptionsImage(reset, Path.Combine(directory, "native-password-reset.png"));
            InvokeOptionsButton(reset.FindControl<Button>("ChangePasswordButton"));
            resetMessage = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(reset);
            ClickOptionsButton(resetMessage, "AcceptButton");
            await WaitNativePropertyAsync(() => !reset.IsVisible);
            check(server.Requests.ContainsKey("POST changePassword.php"),
                "Matching passwords complete the existing reset API workflow and close the native child after confirmation");

            login.FindControl<TextBox>("EmailInput").Text = "synthetic@example.test";
            login.FindControl<TextBox>("PasswordInput").Text = "synthetic-password";
            login.ViewModel.SaveUserCredentials = false;
            SaveNativeOptionsImage(login, Path.Combine(directory, "native-login.png"));
            InvokeOptionsButton(login.FindControl<Button>("LoginButton"));
            var account = await loginResult.WaitAsync(TimeSpan.FromSeconds(5));
            check(account?.User.UserName == "synthetic" && account.Token == "synthetic-token" && credentials.PersistentValue == "[]",
                "Native Login returns the authenticated user through the desktop service without persisting unchecked credentials");

            var registrationResult = service.RegisterAsync(server.Endpoint);
            var registration = await WaitNativeOwnedAsync<Native.RegistrationWindow>(_window);
            await WaitNativePropertyAsync(() => registration.ViewModel.CaptchaResponse != null);
            registration.ViewModel.Email = "new@example.test";
            registration.ViewModel.EmailRepeat = "new@example.test";
            registration.ViewModel.Password = "synthetic-password";
            registration.ViewModel.PasswordRepeat = "mismatch";
            registration.ViewModel.CaptchaCode = "synthetic-code";
            check(!registration.ViewModel.CanRegister && !string.IsNullOrWhiteSpace(registration.ViewModel.ErrorText) &&
                  registration.FindControl<Image>("CaptchaImage").Source != null,
                "Native registration renders its captcha and blocks mismatched credentials through the original validation");
            registration.FindControl<TextBox>("PasswordRepeatInput").Text = "synthetic-password";
            await WaitNativePropertyAsync(() => registration.ViewModel.CanRegister);
            InvokeOptionsButton(registration.FindControl<Button>("RegisterButton"));
            var registrationMessage = await WaitNativeOwnedAsync<FlowBlox.AvaloniaDesktop.Dialogs.MessageBoxWindow>(registration);
            ClickOptionsButton(registrationMessage, "AcceptButton");
            check(await registrationResult && server.Requests.ContainsKey("POST register.php"),
                "Native registration submits the corrected original request and closes only after the success message");

            var user = new FbUserData { FirstName = "Original", LastName = "Example", UserName = "synthetic" };
            var api = new FlowBloxWebApiService(server.Endpoint);
            var cancelled = service.EditUserAsync(api, "synthetic-token", user);
            var profile = await WaitNativeOwnedAsync<Native.EditUserPropertiesWindow>(_window);
            profile.FindControl<TextBox>("FirstNameInput").Text = "Discarded";
            InvokeOptionsButton(profile.FindControl<Button>("BackButton"));
            check(!await cancelled && user.FirstName == "Original" && !server.Requests.ContainsKey("PUT userinfo.php"),
                "Native profile Back discards its draft without updating the user or API");
            var saved = service.EditUserAsync(api, "synthetic-token", user);
            profile = await WaitNativeOwnedAsync<Native.EditUserPropertiesWindow>(_window);
            profile.FindControl<TextBox>("FirstNameInput").Text = "Updated";
            await Task.Delay(25);
            InvokeOptionsButton(profile.FindControl<Button>("SaveButton"));
            check(await saved.WaitAsync(TimeSpan.FromSeconds(5)) && user.FirstName == "Updated",
                "Native profile Save uses the existing API and updates the shared user before closing");
        }
        finally
        {
            projectApi.PersistentValue = previousProjectApi;
            extensionApi.PersistentValue = previousExtensionApi;
            credentials.PersistentValue = previousCredentials;
        }
    }
}

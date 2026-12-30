using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using FlowBlox.Core.Constants;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Util;
using Native = FlowBlox.UICore.Avalonia.Views;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckNativeExtensionFormsAsync(Action<bool, string> check, string directory)
    {
        await using var server = new AccountApiServer(string.Empty);
        var option = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.ApiExtensionServiceBaseUrl);
        var previousEndpoint = option.PersistentValue;
        option.PersistentValue = server.Endpoint;
        var assembly = typeof(FlowBloxProject).Assembly;
        Func<Task<string>> selectLibrary = () => Task.FromResult(assembly.Location);
        try
        {
            var create = new Native.CreateExtensionWindow("synthetic-token", selectLibrary);
            var completion = create.ShowDialog<bool>(_window);
            try
            {
                check(!create.FindControl<Button>("CreateButton").IsEffectivelyEnabled,
                    "Native extension creation requires its name and description before enabling Create");
                InvokeOptionsButton(create.FindControl<Button>("ExtractMetadataButton"));
                await WaitNativePropertyAsync(() => create.ViewModel.CanCreate);
                check(create.FindControl<TextBox>("NameInput").Text == assembly.GetName().Name &&
                      !string.IsNullOrWhiteSpace(create.FindControl<TextBox>("DescriptionInput").Text),
                    "Native extension metadata extraction fills the editable form from the selected local assembly without loading an extension");
                create.UpdateLayout();
                SaveNativeOptionsImage(create, Path.Combine(directory, "native-create-extension.png"));
                InvokeOptionsButton(create.FindControl<Button>("CreateButton"));
                check(await completion.WaitAsync(TimeSpan.FromSeconds(5)) &&
                      server.Requests["POST extension.php"].Value<string>("Name") == assembly.GetName().Name,
                    "Native extension Create submits the extracted metadata through the original API and closes on success");
            }
            finally
            {
                if (create.IsVisible)
                    create.Close(false);
            }

            var extension = new FbExtensionResult { Guid = Guid.NewGuid(), Name = "Synthetic extension" };
            var version = new Native.CreateExtensionVersionWindow("synthetic-token", extension, selectLibrary);
            var versionCompletion = version.ShowDialog<bool>(_window);
            try
            {
                InvokeOptionsButton(version.FindControl<Button>("ExtractMetadataButton"));
                await WaitNativePropertyAsync(() => version.ViewModel.CanCreate);
                version.FindControl<TextBox>("VersionInput").Text = "1.2";
                await Task.Delay(25);
                check(!version.FindControl<Button>("CreateButton").IsEffectivelyEnabled &&
                      version.ViewModel.DetectedAssemblyName == assembly.GetName().Name,
                    "Native extension-version metadata remains visible while an incomplete version disables Create");
                version.FindControl<TextBox>("VersionInput").Text = "1.2.3";
                await WaitNativePropertyAsync(() => version.ViewModel.CanCreate);
                InvokeOptionsButton(version.FindControl<Button>("CreateButton"));
                check(await versionCompletion.WaitAsync(TimeSpan.FromSeconds(5)) &&
                      server.Requests["POST version.php"].Value<string>("Version") == "1.2.3",
                    "Native extension-version Create submits the corrected version for its selected extension");
            }
            finally
            {
                if (version.IsVisible)
                    version.Close(false);
            }
        }
        finally
        {
            option.PersistentValue = previousEndpoint;
        }
    }
}

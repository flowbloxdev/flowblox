using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util.Vault;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Resolver;
using FlowBlox.UICore.ViewModels;
using FlowBlox.UICore.Views;
using MahApps.Metro.IconPacks;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckDefaultFieldReferenceInsertionAsync(Window window, StackPanel content, Action<bool, string> check)
    {
        foreach (var scenario in new[] { "default", "password", "custom" })
        {
            content.Children.Clear();
            var field = new FieldElement(FieldTypes.Text)
            {
                Name = "LoginInput",
                UserField = true,
                UserFieldType = UserFieldTypes.Input,
                DefaultValue = "demo-user",
                IsPassword = scenario == "password"
            };
            if (scenario == "custom")
                field.StringValue = "before  after";
            if (scenario == "password")
                field.StringValue = "existing-password";

            var model = new PropertyControlResolver(window).Resolve(
                typeof(FieldElement).GetProperty(nameof(FieldElement.StringValue)), field, false, null,
                new PropertyControlBindingContext(field));
            content.Children.Add(model.Control);
            await Task.Delay(50);
            window.UpdateLayout();
            var code = MenuVisuals<ICSharpCode.AvalonEdit.TextEditor>(model.Control).SingleOrDefault();
            if (code != null)
            {
                code.SelectionStart = scenario == "custom" ? 7 : 0;
                code.SelectionLength = 0;
            }

            Exception failure = null;
            window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                var dialog = Application.Current.Windows.OfType<FieldSelectionWindow>().Single();
                try
                {
                    var viewModel = (FieldSelectionWindowViewModel)dialog.DataContext;
                    viewModel.SelectionMode = FieldSelectionMode.Vault;
                    var list = (ListView)dialog.FindName("VaultListView");
                    list.ItemsSource = new[] { new VaultReference("Login", "Synthetic reference", false, "$Vault::Login") };
                    list.SelectedIndex = 0;
                    viewModel.OkCommand.Execute(null);
                }
                catch (Exception exception)
                {
                    failure = exception;
                    dialog.Close();
                }
            }));
            var fieldButton = MenuVisuals<Button>(model.Control).Single(button =>
                button.Content is PackIconMaterial icon && icon.Kind == PackIconMaterialKind.Variable);
            fieldButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            if (failure != null)
                throw failure;
            await Task.Delay(50);
            var expected = scenario == "custom" ? "before $Vault::Login after" : "$Vault::Login";
            var expectedDefault = scenario == "password" ? null : "demo-user";
            check(field.StringValue == expected && field.DefaultValue == expectedDefault,
                $"Field selection replaces a displayed default and preserves custom caret insertion ({scenario})");
        }
    }
}

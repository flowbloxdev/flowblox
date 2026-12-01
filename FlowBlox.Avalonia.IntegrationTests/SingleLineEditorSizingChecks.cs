using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Factory.PropertyView;
using FlowBlox.UICore.Resolver;
using ICSharpCode.AvalonEdit;

namespace FlowBlox.Avalonia.IntegrationTests;

internal sealed partial class WorkspaceIntegrationChecks
{
    private async Task CheckSingleLineEditorSizingAsync(string directory, Action<bool, string> check)
    {
        var codeField = new FieldElement(FieldTypes.Text)
        {
            Name = "CodeValue",
            UserField = true,
            UserFieldType = UserFieldTypes.Memory,
            DisplayMode = FieldDisplayMode.SingleLine,
            StringValue = new string('W', 80)
        };
        var plainField = new FieldElement(FieldTypes.Text)
        {
            Name = "PlainValue",
            UserField = true,
            UserFieldType = UserFieldTypes.Memory,
            DisplayMode = FieldDisplayMode.SingleLine,
            StringValue = codeField.StringValue
        };
        var window = new Window { Width = 420, Height = 420, ShowInTaskbar = false, ShowActivated = false };
        window.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/FlowBlox.UICore;component/Views/Styles/HostedControlStyles.xaml", UriKind.Relative)
        });
        window.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("/FlowBlox.UICore;component/Views/Styles/PropertyViewStyles.xaml", UriKind.Relative)
        });
        var property = typeof(FieldElement).GetProperty(nameof(FieldElement.StringValue));
        var codeRoot = new PropertyControlResolver(window).Resolve(
            property, codeField, false, null, new PropertyControlBindingContext(codeField)).Control;
        var plainRoot = new MultilineTextBoxFactory(property, plainField, false).Create(new FlowBloxTextBoxAttribute
        {
            IsMultilineMember = nameof(FieldElement.IsMultiline)
        });
        var panel = new StackPanel { Margin = new Thickness(16), VerticalAlignment = VerticalAlignment.Top };
        panel.Children.Add(codeRoot);
        panel.Children.Add(plainRoot);
        window.Content = panel;
        try
        {
            window.Show();
            await Task.Delay(150);
            window.UpdateLayout();
            var code = MenuVisuals<TextEditor>(codeRoot).Single();
            var plain = MenuVisuals<TextBox>(plainRoot).Single();
            var codeViewer = MenuVisuals<ScrollViewer>(code).First();
            var plainViewer = MenuVisuals<ScrollViewer>(plain).First();
            check(codeViewer.ComputedHorizontalScrollBarVisibility == Visibility.Visible
                && plainViewer.ComputedHorizontalScrollBarVisibility == Visibility.Visible,
                "Long single-line values expose horizontal scrollbars in both editor factories");
            check(code.ActualHeight >= 24 + SystemParameters.HorizontalScrollBarHeight
                && codeViewer.ViewportHeight >= code.TextArea.TextView.DefaultLineHeight,
                "AvalonEdit reserves a readable text line above its horizontal scrollbar");
            check(plain.ActualHeight >= 24 + SystemParameters.HorizontalScrollBarHeight
                && plainViewer.ViewportHeight >= plain.FontSize * plain.FontFamily.LineSpacing,
                "The regular TextBox also reserves readable text above its horizontal scrollbar");
            CaptureProjectCards(window, Path.Combine(directory, "single-line-scrollbars.png"));

            window.Width = 1400;
            await Task.Delay(120);
            check(code.Height == 24 && plain.Height == 24,
                "Editors return to compact height when widening removes horizontal overflow");
            window.Width = 420;
            await Task.Delay(120);
            check(code.Height > 24 && plain.Height > 24,
                "Narrowing restores the extra scrollbar height automatically");
            codeField.DisplayMode = FieldDisplayMode.Multiline;
            plainField.DisplayMode = FieldDisplayMode.Multiline;
            await Task.Delay(50);
            code.Height = 100;
            plain.Height = 100;
            codeField.StringValue = "short";
            plainField.StringValue = "short";
            FlowBloxComponentHelper.RaisePropertyChanged(codeField, nameof(FieldElement.StringValue));
            FlowBloxComponentHelper.RaisePropertyChanged(plainField, nameof(FieldElement.StringValue));
            await Task.Delay(120);
            check(code.Height == 100 && plain.Height == 100,
                "Scrollbar changes preserve manually resized multiline editor heights");
            codeField.DisplayMode = FieldDisplayMode.SingleLine;
            plainField.DisplayMode = FieldDisplayMode.SingleLine;
            await Task.Delay(100);
            check(code.Height == 24 && plain.Height == 24,
                "Switching back to short single-line values restores compact editors");
            panel.Children.Clear();
            panel.Children.Add(codeRoot);
            panel.Children.Add(plainRoot);
            await Task.Delay(100);
            codeField.StringValue = new string('W', 80);
            FlowBloxComponentHelper.RaisePropertyChanged(codeField, nameof(FieldElement.StringValue));
            await Task.Delay(100);
            check(code.Height > 24, "Reloaded editors reconnect horizontal scrollbar sizing");
        }
        finally
        {
            window.Close();
        }
    }
}

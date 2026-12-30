using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using FlowBlox.UICore.Avalonia.Factory.Adapter;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.Avalonia.ViewModels;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.FieldSelection;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Utilities;
using TextBoxHelper = FlowBlox.UICore.Shared.Utilities.PropertyTextInsertion;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class InnerContentView : UserControl
{
    public InnerContentView()
    {
        InitializeComponent();
        AddAction("Copy", DisplayContentTexts.Get("Tooltip_CopyToClipboard"), nameof(InnerContentViewModel.CopyCommand));
        AddAction("ExportText", EditContentTexts.Get("Toolbar_ExportText_Tooltip"), nameof(InnerContentViewModel.ExportTextToFileCommand));
        AddAction("ExportBytes", EditContentTexts.Get("Toolbar_ExportBase64_Tooltip"), nameof(InnerContentViewModel.ExportBase64ToFileCommand));
        AddAction("ImportText", EditContentTexts.Get("Toolbar_ImportText_Tooltip"), nameof(InnerContentViewModel.ImportTextFromFileCommand), nameof(InnerContentViewModel.CanEdit));
        AddAction("ImportBytes", EditContentTexts.Get("Toolbar_ImportBytes_Tooltip"), nameof(InnerContentViewModel.ImportBytesFromFileCommand), nameof(InnerContentViewModel.CanEdit));
        var fields = new Button { Content = ActionImage.Create("FlowBlox.Image.FieldSelection"), Margin = new Thickness(2) };
        fields.Bind(IsVisibleProperty, new Binding(nameof(InnerContentViewModel.ShowFieldPlaceholderButton)));
        ToolTip.SetTip(fields, EditContentTexts.Get("Toolbar_InsertPlaceholder_Tooltip"));
        fields.Click += async (_, _) => await InsertPlaceholderAsync();
        Toolbar.Children.Add(fields);
        Toolbar.Children.Add(new TextBlock { Text = EditContentTexts.Get("Label_Syntax"), Margin = new Thickness(8, 0), VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center });
        var syntax = new ComboBox { Name = "SyntaxSelector", MinWidth = 130, Margin = new Thickness(2) };
        syntax.Bind(ItemsControl.ItemsSourceProperty, new Binding(nameof(InnerContentViewModel.AvailableContentTypes)));
        syntax.Bind(ComboBox.SelectedItemProperty, new Binding(nameof(InnerContentViewModel.SelectedContentType)) { Mode = BindingMode.TwoWay });
        Toolbar.Children.Add(syntax);
        AddAction("Format", EditContentTexts.Get("Toolbar_FormatDocument_Tooltip"), nameof(InnerContentViewModel.FormatDocumentCommand), nameof(InnerContentViewModel.CanFormatDocument));
    }

    private void AddAction(string icon, string label, string command, string? visible = null)
    {
        var button = new Button { Name = icon + "Button", Content = ActionImage.Create("FlowBlox.Image." + icon), Margin = new Thickness(2) };
        ToolTip.SetTip(button, label);
        button.Bind(Button.CommandProperty, new Binding(command));
        if (visible != null)
            button.Bind(IsVisibleProperty, new Binding(visible));
        Toolbar.Children.Add(button);
    }

    private async Task InsertPlaceholderAsync()
    {
        if (DataContext is not InnerContentViewModel model || !model.ShowFieldPlaceholderButton || TopLevel.GetTopLevel(this) is not Window owner)
            return;
        var picker = new FieldSelectionWindow(new FieldSelectionWindowArgs
        {
            SelectionMode = FieldSelectionMode.Options,
            IsRequired = false,
            HideRequired = true,
            AllowedFieldSelectionModes = new[] { FieldSelectionMode.ProjectProperties, FieldSelectionMode.Options }
        });
        if (!await picker.ShowDialog<bool>(owner) || picker.Result == null)
            return;
        var adapter = new AvaloniaEditAdapter(Editor);
        if (picker.Result.SelectionMode == FieldSelectionMode.Options)
            TextBoxHelper.ApplyOptionElementsToTextBox(picker.Result.SelectedOptions, adapter);
        else
            TextBoxHelper.ApplyProjectPropertyElementsToTextBox(picker.Result.SelectedProjectProperties, adapter);
        adapter.Focus();
    }
}

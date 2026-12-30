using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using AvaloniaEdit.Document;
using AvaloniaEdit.Highlighting;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.ViewModels;

/// <summary>
/// Supplies a native document and OS/clipboard operations to the original content model.
/// </summary>
public sealed class InnerContentViewModel : UICore.ViewModels.InnerContentViewModelBase, IDisposable
{
    private readonly Func<TopLevel?> _owner;
    private readonly TextDocument _document = new();

    public InnerContentViewModel(Func<TopLevel?> owner) : base(
        HighlightingManager.Instance.HighlightingDefinitions.Select(definition => definition.Name))
    {
        _owner = owner;
        _document.TextChanged += DocumentChanged;
    }

    public TextDocument Document => _document;
    protected override string DocumentText { get => _document.Text; set => _document.Text = value; }
    public IHighlightingDefinition? SelectedHighlightingDefinition =>
        SelectedContentType == DefaultContentType ? null : HighlightingManager.Instance.GetDefinition(SelectedContentType);

    private void DocumentChanged(object? sender, EventArgs args) => NotifyContentChanged();

    protected override void Copy() => _ = RunAsync(async () =>
    {
        if (_owner()?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(ContentText);
    });

    protected override void ImportTextFromFile() => _ = RunAsync(() => ImportAsync(false));
    protected override void ImportBytesFromFile() => _ = RunAsync(() => ImportAsync(true));
    protected override void ExportTextToFile() => _ = RunAsync(() => ExportAsync(false));
    protected override void ExportBase64ToFile() => _ = RunAsync(() => ExportAsync(true));
    protected override void ReportFormattingError() => _ = ShowErrorAsync(EditContentTexts.Get("Error_DocumentFormatting"));

    private async Task ImportAsync(bool binary)
    {
        if (!CanEdit || _owner() is not TopLevel owner)
            return;
        var files = await owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            Title = EditContentTexts.Get(binary ? "Toolbar_ImportBytes_Tooltip" : "Toolbar_ImportText_Tooltip")
        });
        var file = files.FirstOrDefault();
        if (file == null || !CanEdit)
            return;
        await using var stream = await file.OpenReadAsync();
        if (binary)
        {
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer);
            ContentText = Convert.ToBase64String(buffer.ToArray());
            SelectedContentType = DefaultContentType;
        }
        else
        {
            using var reader = new StreamReader(stream);
            ContentText = await reader.ReadToEndAsync();
            SelectedContentType = GuessContentTypeFromExtension(Path.GetExtension(file.Name));
        }
    }

    private async Task ExportAsync(bool binary)
    {
        byte[]? bytes = null;
        if (binary)
        {
            var buffer = new byte[ContentText.Length];
            if (!Convert.TryFromBase64String(ContentText, buffer, out var length))
            {
                await ShowErrorAsync(EditContentTexts.Get("Error_InvalidBase64"));
                return;
            }
            bytes = buffer.AsSpan(0, length).ToArray();
        }
        if (_owner() is not TopLevel owner)
            return;
        await Utilities.StorageFiles.SaveBytesAsync(owner, binary ? "content.bin" : "content.txt",
            bytes ?? System.Text.Encoding.UTF8.GetBytes(ContentText),
            EditContentTexts.Get(binary ? "Toolbar_ExportBase64_Tooltip" : "Toolbar_ExportText_Tooltip"));
    }

    private async Task RunAsync(Func<Task> action)
    {
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Native content editor operation failed.", exception);
            await ShowErrorAsync(exception.Message);
        }
    }

    private static Task ShowErrorAsync(string message) => FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>()
        .ShowMessageBoxAsync(message, EditContentTexts.Get("Error_InvalidContent_Title"), FlowBloxMessageBoxTypes.Warning);

    public void Dispose() => _document.TextChanged -= DocumentChanged;
}

using System.Collections.Specialized;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using FlowBlox.AIAssistant.History;
using FlowBlox.AIAssistant.Models;
using FlowBlox.UICore.ViewModels;

namespace FlowBlox.UICore.Avalonia.Views;

public partial class AIAssistantControl : UserControl, IDisposable
{
    private bool _disposed;

    public AIAssistantViewModel ViewModel { get; }
    public event EventHandler? ConfigurationRequested;
    public event EventHandler? QuickStartRequested;

    public AIAssistantControl(AIAssistantViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        DataContext = viewModel;
        PromptTextBox.AddHandler(KeyDownEvent, Prompt_KeyDown, RoutingStrategies.Tunnel);
        TranscriptList.ItemTemplate = new FuncDataTemplate<AssistantTranscriptLine>((line, _) =>
            new AssistantTranscriptCard(line!, viewModel.ChatViewModel));
        viewModel.ChatViewModel.Transcript.CollectionChanged += Transcript_Changed;
    }

    private void Configure_Click(object? sender, RoutedEventArgs e) => ConfigurationRequested?.Invoke(this, EventArgs.Empty);

    private void QuickStart_Click(object? sender, RoutedEventArgs e) => QuickStartRequested?.Invoke(this, EventArgs.Empty);

    private void OpenHistory_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control control)
            ViewModel.HistoryViewModel.OpenHistoryCommand.Execute(control.DataContext);
    }

    private void DeleteHistory_Click(object? sender, RoutedEventArgs e)
    {
        if (sender is Control control)
            ViewModel.HistoryViewModel.DeleteHistoryCommand.Execute(control.DataContext);
    }

    private void Prompt_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && ViewModel.ChatViewModel.StopCommand.CanExecute(null))
        {
            ViewModel.ChatViewModel.StopCommand.Execute(null);
            e.Handled = true;
            return;
        }
        if (e.Key != Key.Enter)
            return;

        if (e.KeyModifiers is KeyModifiers.Control or KeyModifiers.Alt)
        {
            PromptTextBox.SelectedText = Environment.NewLine;
            e.Handled = true;
            return;
        }

        if (e.KeyModifiers == KeyModifiers.None && ViewModel.ChatViewModel.SubmitCommand.CanExecute(null))
        {
            ViewModel.ChatViewModel.SubmitCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void Transcript_Changed(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (TranscriptScroll.Extent.Height - TranscriptScroll.Viewport.Height - TranscriptScroll.Offset.Y > 32)
            return;

        Dispatcher.UIThread.Post(() =>
        {
            if (!_disposed)
                TranscriptScroll.ScrollToEnd();
        }, DispatcherPriority.Loaded);
    }

    public void Dispose()
    {
        _disposed = true;
        ViewModel.ChatViewModel.Transcript.CollectionChanged -= Transcript_Changed;
        ViewModel.Dispose();
    }
}

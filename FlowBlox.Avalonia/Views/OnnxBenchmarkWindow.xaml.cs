#nullable enable

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using FlowBlox.AvaloniaDesktop.Commands;
using FlowBlox.AvaloniaDesktop.Resources;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Util.LocalAI;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Utilities;
using FlowBlox.UICore.ViewModels.PropertyWindow;
using MahApps.Metro.Controls;
using MahApps.Metro.IconPacks;

namespace FlowBlox.AvaloniaDesktop.Views;

public partial class OnnxBenchmarkWindow : MetroWindow
{
    private readonly OnnxProviderBenchmark _benchmark;
    private static readonly AiExecutionProviders[] Providers =
        [AiExecutionProviders.CPU, AiExecutionProviders.CUDA, AiExecutionProviders.OpenVINO, AiExecutionProviders.DirectML];
    private readonly ObservableCollection<OnnxBenchmarkProviderCard> _cards = [];
    private CancellationTokenSource? _run;
    private bool _comparisonComplete;

    internal AiExecutionProviders? SelectedProvider { get; private set; }
    internal bool RestartRequested { get; private set; }
    internal bool BenchmarkCompleted { get; private set; }

    public OnnxBenchmarkWindow(OnnxProviderBenchmark benchmark)
    {
        _benchmark = benchmark;
        InitializeComponent();
        Title = HeaderText.Text = Text("Title");
        DescriptionText.Text = Text("Description");
        CloseButton.Content = Text("Close");
        StartButton.Content = Text("Start");
        StopButton.Content = Text("Stop");
        ProviderCards.ItemsSource = _cards;
        StepsList.ItemsSource = _cards;
        StepsHeader.Text = Text("Steps");
        ApplyButton.ItemsSource = new[]
        {
            CreateApplyAction("ApplyRestart", PackIconMaterialKind.Restart, restart: true),
            CreateApplyAction("Apply", PackIconMaterialKind.Check, restart: false)
        };
        ApplyButton.SelectedIndex = 0;
        ResetCards();
    }

    internal static string Text(string key) =>
        FlowBloxResourceUtil.GetLocalizedString($"OnnxBenchmark_{key}", typeof(FlowBloxMainUITexts));

    private static string Format(string key, params object[] arguments) =>
        string.Format(CultureInfo.CurrentCulture, Text(key), arguments);

    private PropertyWindowCommitActionViewModel CreateApplyAction(string key, PackIconMaterialKind icon, bool restart) =>
        new()
        {
            OptionValue = key,
            DisplayName = Text(key),
            IconKind = icon,
            IconColor = "#2E8B57",
            Command = new AsyncActionCommand(() =>
            {
                if (_run == null && _comparisonComplete &&
                    ProviderCards.SelectedItem is OnnxBenchmarkProviderCard { CanSelect: true } card)
                {
                    SelectedProvider = card.Provider;
                    RestartRequested = restart;
                    DialogResult = true;
                }

                return Task.CompletedTask;
            })
        };

    private void ResetCards()
    {
        _cards.Clear();
        foreach (var provider in Providers)
            SetCard(provider, "Waiting");
    }

    private OnnxBenchmarkProviderCard SetCard(
        AiExecutionProviders provider,
        string status,
        OnnxProviderBenchmarkResult? result = null,
        bool recommended = false)
    {
        var card = new OnnxBenchmarkProviderCard
        {
            Provider = provider,
            Status = Text(status),
            ErrorDetails = result?.TimedOut == true ? Text("Timeout") : result?.ErrorDetails ?? result?.Error,
            Timings = result is { Succeeded: true }
                ? Format("ProviderElapsed", result.ClassificationElapsed.TotalSeconds,
                    result.GenerationElapsed.TotalSeconds, result.Elapsed.TotalSeconds)
                : null,
            IsRecommended = recommended,
            IsRunning = status == "Running"
        };
        var index = Array.IndexOf(Providers, provider);
        if (index < _cards.Count)
            _cards[index] = card;
        else
            _cards.Add(card);
        return card;
    }

    private async void Window_ContentRendered(object? sender, EventArgs e)
    {
        ContentRendered -= Window_ContentRendered;
        await StartBenchmarkAsync();
    }

    private async void Start_Click(object sender, RoutedEventArgs e) => await StartBenchmarkAsync();

    private async Task StartBenchmarkAsync()
    {
        if (_run != null)
            return;

        using var run = new CancellationTokenSource();
        _run = run;
        _comparisonComplete = false;
        ResetCards();
        StartButton.IsEnabled = false;
        CloseButton.IsEnabled = false;
        StopButton.IsEnabled = true;
        ApplyButton.IsEnabled = false;
        BenchmarkProgress.Value = 0;
        BenchmarkProgress.IsIndeterminate = true;
        StatusText.Text = Text("Detecting");
        var outcomes = new List<OnnxProviderBenchmarkResult>();
        AiExecutionProviders? runningProvider = null;

        try
        {
            var candidates = await Task.Run(_benchmark.GetCandidates, run.Token);
            run.Token.ThrowIfCancellationRequested();
            BenchmarkProgress.IsIndeterminate = false;
            BenchmarkProgress.Maximum = candidates.Count;
            foreach (var provider in Providers.Except(candidates))
                SetCard(provider, "Incompatible");

            for (var index = 0; index < candidates.Count; index++)
            {
                var provider = candidates[index];
                runningProvider = provider;
                StatusText.Text = Format("Testing", index + 1, candidates.Count, provider);
                ProviderCards.ScrollIntoView(SetCard(provider, "Running"));
                var outcome = await _benchmark.RunAsync(provider, run.Token);
                run.Token.ThrowIfCancellationRequested();
                outcomes.Add(outcome);
                SetCard(provider, outcome.Succeeded ? "Measured" : "ProviderFailed", outcome);
                runningProvider = null;
                BenchmarkProgress.Value = index + 1;
            }

            run.Token.ThrowIfCancellationRequested();
            _comparisonComplete = true;
            var recommendation = outcomes.Where(result => result.Succeeded)
                .OrderBy(result => result.Elapsed)
                .FirstOrDefault();
            StatusText.Text = Text(recommendation == null ? "NoResult" : "Complete");
            if (recommendation == null)
                return;

            var previousSelection = ProviderCards.SelectedItem as OnnxBenchmarkProviderCard;
            var recommendedCard = SetCard(recommendation.Provider, "Measured", recommendation, recommended: true);
            ProviderCards.SelectedItem = previousSelection == null || previousSelection.Provider == recommendation.Provider
                ? recommendedCard
                : previousSelection;
            BenchmarkCompleted = true;
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested)
        {
            StatusText.Text = Text("Cancelled");
            if (runningProvider.HasValue)
                SetCard(runningProvider.Value, "ProviderStopped");
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn("The ONNX benchmark could not be completed.", exception);
            StatusText.Text = Text("Failed");
        }
        finally
        {
            _run = null;
            BenchmarkProgress.IsIndeterminate = false;
            CloseButton.IsEnabled = true;
            StopButton.IsEnabled = false;
            StartButton.IsEnabled = true;
            RefreshApplyButton();
        }
    }

    private void ApplyAction_Changed(object sender, SelectionChangedEventArgs e)
    {
        ApplyButton.Command = (ApplyButton.SelectedItem as PropertyWindowCommitActionViewModel)?.Command;
    }

    private void ProviderSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (ProviderCards.SelectedItem is OnnxBenchmarkProviderCard { CanSelect: false })
            ProviderCards.SelectedItem = e.RemovedItems.OfType<OnnxBenchmarkProviderCard>()
                .FirstOrDefault(card => card.CanSelect && _cards.Contains(card));

        RefreshApplyButton();
    }

    private async void ErrorDetails_Click(object sender, RoutedEventArgs e)
    {
        var card = (sender as Button)?.DataContext as OnnxBenchmarkProviderCard;
        if (card?.ErrorDetails == null)
            return;

        try
        {
            FlowBloxEditingHelper.OpenUsingEditor(card.ErrorDetails, $"ONNX Benchmark - {card.Provider}");
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Warn($"Could not open the ONNX benchmark log for {card.Provider}.", exception);
            await MessageBoxHelper.ShowMessageBoxAsync(this, Text("ErrorLogTitle"),
                Format("OpenErrorLogFailed", exception.Message));
        }
    }

    private void RefreshApplyButton() =>
        ApplyButton.IsEnabled = _run == null && _comparisonComplete &&
                                ProviderCards.SelectedItem is OnnxBenchmarkProviderCard { CanSelect: true };

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        if (_run == null)
            return;

        StopButton.IsEnabled = false;
        StatusText.Text = Text("Cancelling");
        _run.Cancel();
    }

    private void Window_Closing(object? sender, CancelEventArgs e) => e.Cancel = _run != null;
}

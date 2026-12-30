using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using FlowBlox.AIAssistant.Builder;
using FlowBlox.AIAssistant.Models;
using FlowBlox.AIAssistant.Services;
using FlowBlox.Core.Util;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.ViewModels;

public sealed class AiAssistantDebugViewModel : INotifyPropertyChanged, IDisposable
{
    private readonly AiAssistantService _service;
    private readonly Action<Action> _dispatch;
    private AssistantDebugSnapshot _snapshot;
    private AiAssistantDebugTopicCard _selectedTopic;
    private AiAssistantDebugCard? _selectedCard;
    private bool _disposed;
    private int _refreshPending;
    private bool _refreshingCards;

    public ObservableCollection<AiAssistantDebugTopicCard> Topics { get; } = new();
    public ObservableCollection<AiAssistantDebugCard> Cards { get; } = new();
    public AiAssistantSystemMessageFilters SystemMessageFilters { get; } = new();
    public IReadOnlyList<AiAssistantDebugCard> SelectedCards { get; private set; } = [];
    public bool IsUsageTopic => SelectedTopic.Topic == AiAssistantDebugTopic.Usage;
    public bool IsSystemMessagesTopic => SelectedTopic.Topic == AiAssistantDebugTopic.SystemMessages;
    public bool IsMessageTopic => !IsUsageTopic && !IsSystemMessagesTopic;
    public long VisibleSystemMessageTokens { get; private set; }
    public string SelectionTitle => SelectedCards.Count == 1
        ? SelectedCards[0].Title
        : string.Format(CultureInfo.CurrentCulture, Text("SelectionTitle"), SelectedCards.Count);
    public string SelectionTokens => string.Format(
        CultureInfo.CurrentCulture,
        Text(IsUsageTopic ? "ProcessedTokens" : "Tokens"),
        SelectedCards.Sum(card => card.EstimatedTokens));
    public string SelectionStatistics => string.Format(
        CultureInfo.CurrentCulture,
        Text("SelectionStatistics"),
        SelectedCards.Count,
        SelectionTokens);
    public AiAssistantChatViewModel Runtime { get; }
    public string RuntimeLabel => Text("Runtime_Label");
    public InnerContentViewModelBase Editor { get; }
    public string Title => Text("Title");
    public string PinTooltip => Text("RuntimeBindingTooltip");
    public string EmptyText => Text("Empty");
    public bool IsEmpty => Cards.Count == 0;
    public string Statistics { get; private set; } = string.Empty;
    public string ContextStatistics { get; private set; } = string.Empty;
    public AiAssistantDebugTopicCard SelectedTopic
    {
        get => _selectedTopic;
        set
        {
            if (value == null || _selectedTopic == value)
                return;

            _selectedTopic = value;
            Changed(nameof(SelectedTopic));
            Changed(nameof(IsUsageTopic));
            Changed(nameof(IsSystemMessagesTopic));
            Changed(nameof(IsMessageTopic));
            RefreshCards();
        }
    }
    public AiAssistantDebugCard? SelectedCard
    {
        get => _selectedCard;
        set
        {
            SetSelectedCards(value == null ? [] : [value]);
        }
    }

    public AiAssistantDebugViewModel(
        AiAssistantService service,
        AiAssistantChatViewModel runtime,
        InnerContentViewModelBase editor,
        Action<Action> dispatch)
    {
        _service = service;
        Runtime = runtime;
        _dispatch = dispatch;
        Editor = editor;
        Editor.IsReadOnly = true;
        Topics.Add(new(AiAssistantDebugTopic.Usage, Text("Usage"), Text("UsageDescription")));
        Topics.Add(new(
            AiAssistantDebugTopic.Summary,
            Text("Summary"),
            Text("SummaryDescription")));
        Topics.Add(new(
            AiAssistantDebugTopic.History,
            Text("History"),
            Text("HistoryDescription")));
        Topics.Add(new(
            AiAssistantDebugTopic.SystemMessages,
            Text("SystemMessages"),
            Text("SystemMessagesDescription")));
        _selectedTopic = Topics[0];
        _service.DebugStateChanged += ServiceChanged;
        _snapshot = _service.GetDebugSnapshot();
        SystemMessageFilters.FiltersChanged += FiltersChanged;
        RefreshCards();
    }

    private void FiltersChanged(object? sender, EventArgs args)
    {
        if (IsSystemMessagesTopic)
            RefreshCards();
    }

    public void SetSelectedCards(IEnumerable<AiAssistantDebugCard> selection)
    {
        if (_refreshingCards)
            return;

        var selectedKeys = selection.Select(card => card.Key).ToHashSet(StringComparer.Ordinal);
        SelectedCards = Cards.Where(card => selectedKeys.Contains(card.Key)).ToArray();
        _selectedCard = SelectedCards.FirstOrDefault();
        Editor.ContentText = SelectedCards.Count == 1
            ? SelectedCards[0].Content
            : string.Join("\n\n", SelectedCards.Select(card => card.Title + "\n" + card.Content));
        Changed(nameof(SelectedCards));
        Changed(nameof(SelectedCard));
        Changed(nameof(SelectionTitle));
        Changed(nameof(SelectionTokens));
        Changed(nameof(SelectionStatistics));
    }

    private void ServiceChanged(
        object? sender,
        EventArgs args)
    {
        if (_disposed || Interlocked.Exchange(ref _refreshPending, 1) != 0)
            return;

        _dispatch(() =>
        {
            Interlocked.Exchange(ref _refreshPending, 0);
            if (_disposed)
                return;

            _snapshot = _service.GetDebugSnapshot();
            RefreshCards();
        });
    }

    private int Estimate(string content) => string.IsNullOrEmpty(content) ? 0 :
            (int)Math.Ceiling(content.Length / Math.Max(1d, _snapshot.CharactersPerToken));

    private static string Preview(string content) => TextHelper.ShortenString(
            content,
            220,
            true);

    private void RefreshCards()
    {
        var cards = new List<AiAssistantDebugCard>();
        var rawSystemTokens = _snapshot.SystemMessages.Sum(x => Estimate(x.Content));
        var summaryTokens = Estimate(_snapshot.Summary);
        var activeTokens = _snapshot.History.Where(x => !x.IsSummarized)
            .Sum(x => Estimate(x.Message.CompleteMessage));
        var historicalTokens = _snapshot.History.Where(x => x.IsSummarized)
            .Sum(x => Estimate(x.Message.CompleteMessage));
        ContextStatistics = string.Format(
            CultureInfo.CurrentCulture,
            Text("ContextStatistics"),
            _service.CurrentContextTokens > 0 ? _service.CurrentContextTokens : rawSystemTokens + summaryTokens + activeTokens,
            _service.EffectiveContextLimit);
        switch (SelectedTopic.Topic)
        {
            case AiAssistantDebugTopic.Usage:
                var usage = _service.SessionUsage;
                var unavailable = Text("Unavailable");
                var detail = string.Format(
                    CultureInfo.CurrentCulture,
                    Text("UsageDetails"),
                    usage.UnpricedRequests == 0 ? usage.EstimatedCost.ToString("C2", CultureInfo.GetCultureInfo("en-US")) : unavailable,
                    usage.UnpricedRequests == 0 ? usage.CostWithoutCaching.ToString("C2", CultureInfo.GetCultureInfo("en-US")) : unavailable,
                    usage.UnpricedRequests == 0 ? usage.SavedByCaching.ToString("C2", CultureInfo.GetCultureInfo("en-US")) : unavailable,
                    usage.UnpricedRequests == 0 ? usage.CostSavingRate?.ToString("P1") ?? unavailable : unavailable,
                    _service.CurrentContextTokens,
                    _service.EffectiveContextLimit,
                    _service.EffectiveContextLimit > 0 ? (double)_service.CurrentContextTokens / _service.EffectiveContextLimit : 0,
                    usage.TotalInputTokens,
                    usage.CachedInputTokens,
                    usage.UncachedInputTokens,
                    usage.CacheWriteInputTokens,
                    usage.OutputTokens,
                    usage.TotalTokens,
                    usage.IncompleteUsageRequests == 0 ? usage.CacheHitRate?.ToString("P1") ?? unavailable : unavailable,
                    usage.UnpricedRequests,
                    usage.IncompleteUsageRequests);
                Statistics = string.Format(CultureInfo.CurrentCulture, Text("ProcessedTokens"), usage.TotalTokens);
                cards.Add(new("usage", Text("Usage"), Preview(detail), "", detail, Text("Usage"), usage.TotalTokens, false,
                    "InformationOutline", "")
                {
                    UsageMetrics = CreateUsageMetrics(usage)
                });
                break;
            case AiAssistantDebugTopic.Summary:
                Statistics = string.Format(
                    CultureInfo.CurrentCulture,
                    Text("Tokens"),
                    summaryTokens);
                if (!string.IsNullOrWhiteSpace(_snapshot.Summary))
                    cards.Add(new(
                        "summary",
                        Text("Summary"),
                        Preview(_snapshot.Summary),
                        "",
                        _snapshot.Summary,
                        Text("Summary"),
                        summaryTokens,
                        false,
                        "TextBoxOutline",
                        Text("Summary")));
                break;
            case AiAssistantDebugTopic.History:
                Statistics = string.Format(
                    CultureInfo.CurrentCulture,
                    Text("HistoryStatistics"),
                    activeTokens,
                    historicalTokens);
                for (var i = 0; i < _snapshot.History.Count; i++)
                {
                    var entry = _snapshot.History[i];
                    var pair = entry.Message as AssistantMessagePair;
                    var firstRole = pair != null || entry.Message.Role == "assistant" ? Text("AI") : Text("User");
                    var first = pair?.AssistantRequest ?? entry.Message.CompleteMessage;
                    var response = pair?.ToolApiResponse ?? "";
                    var status = Text(entry.IsSummarized ? "Summarized" : "Active");
                    var content = firstRole + ":\n" + first + (pair != null ? "\n\n" + Text("ToolAPI") + ":\n" + response : "");
                    cards.Add(new(
                        "history:" + i,
                        $"{i + 1} - {firstRole}",
                        Preview(first),
                        pair != null ? Text("ToolAPI") + ": " + Preview(response) : "",
                        content,
                        Text(pair != null ? "Pair" : "Single"),
                        Estimate(entry.Message.CompleteMessage),
                        false,
                        entry.IsSummarized ? "ArchiveOutline" : "MessageTextOutline",
                        status));
                }
                break;
            case AiAssistantDebugTopic.SystemMessages:
                Statistics = string.Format(
                    CultureInfo.CurrentCulture,
                    Text("FilteredSystemStatistics"),
                    _snapshot.SystemMessages.Count(SystemMessageFilters.Includes),
                    _snapshot.SystemMessages.Count,
                    _snapshot.SystemMessages.Where(SystemMessageFilters.Includes).Sum(message => Estimate(message.Content)),
                    rawSystemTokens);
                foreach (var message in _snapshot.SystemMessages.Where(SystemMessageFilters.Includes))
                    cards.Add(new(
                        message.Key,
                        message.IsRuntimeBound ? message.Title : Text(message.Kind.ToString()),
                        Preview(message.Content),
                        "",
                        message.Content,
                        Text(message.Kind.ToString()),
                        Estimate(message.Content),
                        message.IsRuntimeBound,
                        "TextBoxOutline",
                        Text(message.Kind.ToString()))
                    {
                        SystemMessageKind = message.Kind
                    });
                break;
        }
        var selectedKeys = SelectedCards.Select(card => card.Key).ToHashSet(StringComparer.Ordinal);
        _refreshingCards = true;
        for (var i = 0; i < cards.Count; i++)
        {
            if (i == Cards.Count)
                Cards.Add(cards[i]);
            else if (Cards[i] != cards[i])
                    Cards[i] = cards[i];
        }

        while (Cards.Count > cards.Count)
            Cards.RemoveAt(Cards.Count - 1);

        _refreshingCards = false;
        var selection = Cards.Where(card => selectedKeys.Contains(card.Key)).ToArray();
        SetSelectedCards(selection.Length > 0 ? selection : Cards.Take(1));
        VisibleSystemMessageTokens = IsSystemMessagesTopic ? Cards.Sum(card => card.EstimatedTokens) : 0;
        Changed(nameof(VisibleSystemMessageTokens));
        Changed(nameof(Statistics));
        Changed(nameof(ContextStatistics));
        Changed(nameof(IsEmpty));
    }

    private IReadOnlyList<AiAssistantUsageMetric> CreateUsageMetrics(AssistantSessionUsage usage)
    {
        var unavailable = Text("Unavailable");
        var currency = CultureInfo.GetCultureInfo("en-US");
        var priced = usage.UnpricedRequests == 0;
        var contextShare = _service.EffectiveContextLimit > 0
            ? ((double)_service.CurrentContextTokens / _service.EffectiveContextLimit).ToString("P1")
            : unavailable;

        return
        [
            UsageMetric(
                "EstimatedCost",
                priced ? usage.EstimatedCost.ToString("C2", currency) : unavailable,
                "CurrencyUsd"),
            UsageMetric(
                "CostWithoutCaching",
                priced ? usage.CostWithoutCaching.ToString("C2", currency) : unavailable,
                "CashMultiple"),
            UsageMetric(
                "SavedByCaching",
                priced ? usage.SavedByCaching.ToString("C2", currency) : unavailable,
                "PiggyBankOutline"),
            UsageMetric(
                "CostSavingRate",
                priced ? usage.CostSavingRate?.ToString("P1") ?? unavailable : unavailable,
                "Percent"),
            UsageMetric(
                "CurrentContext",
                string.Format(
                    CultureInfo.CurrentCulture,
                    "{0:N0} / {1:N0}",
                    _service.CurrentContextTokens,
                    _service.EffectiveContextLimit),
                "TextBoxOutline"),
            UsageMetric("ContextUtilization", contextShare, "Gauge"),
            UsageMetric("TotalInput", usage.TotalInputTokens.ToString("N0"), "Download"),
            UsageMetric("CachedInput", usage.CachedInputTokens.ToString("N0"), "DatabaseCheck"),
            UsageMetric("UncachedInput", usage.UncachedInputTokens.ToString("N0"), "DatabaseOutline"),
            UsageMetric("CacheWrite", usage.CacheWriteInputTokens.ToString("N0"), "ContentSaveOutline"),
            UsageMetric("Output", usage.OutputTokens.ToString("N0"), "Upload"),
            UsageMetric("TotalProcessed", usage.TotalTokens.ToString("N0"), "Sigma"),
            UsageMetric(
                "CacheHitRate",
                usage.IncompleteUsageRequests == 0 ? usage.CacheHitRate?.ToString("P1") ?? unavailable : unavailable,
                "ChartBar"),
            UsageMetric("Requests", usage.Requests.ToString("N0"), "MessageTextOutline"),
            UsageMetric("UnpricedRequests", usage.UnpricedRequests.ToString("N0"), "CashRemove"),
            UsageMetric("IncompleteUsage", usage.IncompleteUsageRequests.ToString("N0"), "AlertCircleOutline")
        ];
    }

    private static AiAssistantUsageMetric UsageMetric(string key, string value, string icon) => new()
    {
        Label = Text("Usage_" + key),
        Value = value,
        Icon = icon
    };

    internal static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(Shared.Resources.AssistantDebugTexts));

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    public void Dispose()
    {
        _disposed = true;
        (Editor as IDisposable)?.Dispose();
        _service.DebugStateChanged -= ServiceChanged;
        SystemMessageFilters.FiltersChanged -= FiltersChanged;
    }
}

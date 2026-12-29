using FlowBlox.Core.Attributes;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.FlowBlocks.Agents;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Util.DeepCopier;
using FlowBlox.Core.Util.Fields;
using Newtonsoft.Json;
using System.ComponentModel.DataAnnotations;
using System.Text;

namespace FlowBlox.Core.Models.Components.IO;

[Display(Name = "ConversationFile_DisplayName", ResourceType = typeof(FlowBloxTexts))]
[PluralDisplayName("ConversationFile_Plural", typeof(FlowBloxTexts))]
public sealed class ConversationFile : DataObjectBase
{
    [Display(Name = "ConversationFile_Question", ResourceType = typeof(FlowBloxTexts))]
    [Required]
    public string Question { get; set; }

    [Display(Name = "ConversationFile_ToolResult", ResourceType = typeof(FlowBloxTexts))]
    public string ToolResult { get; set; }

    [Display(Name = "ConversationFile_ContinueChat", ResourceType = typeof(FlowBloxTexts))]
    public bool ContinueChat { get; set; } = true;

    [Display(Name = "ConversationFile_MaxRounds", ResourceType = typeof(FlowBloxTexts))]
    [Range(1, 1000)]
    public int MaxRounds { get; set; } = 16;

    [Display(Name = "ConversationFile_MaxCharacters", ResourceType = typeof(FlowBloxTexts))]
    public int MaxCharacters { get; set; }

    [Display(Name = "ConversationFile_Threshold", ResourceType = typeof(FlowBloxTexts))]
    public int SummaryThreshold { get; set; }

    [Display(Name = "ConversationFile_Summary", ResourceType = typeof(FlowBloxTexts))]
    public string UpdatedSummary { get; set; }

    [Required]
    [Display(Name = "ConversationFile_SourceSeparator", Description = "ConversationFile_SourceSeparator_Tooltip",
        ResourceType = typeof(FlowBloxTexts))]
    public string SourceSeparator { get; set; } = "--- SOURCE ---";

    private AgentConversation _history;
    private Guid _revision;
    private string _path;
    private bool _archive;
    private bool _compact;

    public override bool CanRead() => true;

    [JsonIgnore, DeepCopierIgnore]
    public override byte[] Content
    {
        get => ReadTurn();
        set => SaveReply(value);
    }

    private byte[] ReadTurn()
    {
        var question = this.Resolve(x => x.Question, required: true);
        var toolResult = this.Resolve(x => x.ToolResult);
        var isToolTurn = !string.IsNullOrWhiteSpace(toolResult);
        var characterLimit = this.Resolve(x => x.MaxCharacters);
        if (characterLimit != 0 && (characterLimit < 256 || !isToolTurn && question.Length > characterLimit))
            throw new ValidationException(FlowBloxTexts.ConversationFile_InvalidLimit);

        LoadSession(isToolTurn);
        var input = isToolTurn
            ? FormatToolResult(toolResult, characterLimit == 0 ? int.MaxValue : characterLimit)
            : question;
        // The search query uses the preceding reply's goals, so build it before appending the input.
        var query = _history.GetQuery(question, isToolTurn);
        _history.Messages.Add(new AIChatMessage { Role = "user", Content = input });

        var summaryThreshold = this.Resolve(x => x.SummaryThreshold);
        _compact = _history.NeedsSummary(summaryThreshold);
        var messages = _history.Messages;
        // Compaction summarizes the older messages. The latest exchange stays available verbatim.
        var previousMessages = _compact ? messages.TakeLast(2).Take(1) : messages.SkipLast(1);
        var earlierMessages = _compact ? messages.SkipLast(2) : Enumerable.Empty<AIChatMessage>();
        var separator = this.Resolve(x => x.SourceSeparator);
        var payload = new
        {
            query,
            corpus = FormatCorpus(messages, separator),
            input,
            previous = JsonConvert.SerializeObject(previousMessages),
            earlier = JsonConvert.SerializeObject(earlierMessages),
            summary = _history.Summary,
            compact = _compact,
            target = Math.Max(256, summaryThreshold / 8)
        };
        return Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(payload));
    }

    private void LoadSession(bool isToolTurn)
    {
        var directory = FlowBloxFieldHelper.ReplaceFieldsInString("$Project::OutputDirectory");
        var session = Guid.Parse(FlowBloxFieldHelper.ReplaceFieldsInString("$Project::SessionGuid"));
        Directory.CreateDirectory(directory);
        _path = Path.Combine(directory, $"{session:N}.json");
        _archive = !isToolTurn && !this.Resolve(x => x.ContinueChat);
        var previous = AgentConversation.Load(_path, true);
        _revision = previous.Revision;
        _history = _archive ? new AgentConversation() : previous;
        _history.Round = isToolTurn ? _history.Round + 1 : 1;

        if (_history.Round > this.Resolve(x => x.MaxRounds))
            throw new InvalidOperationException(FlowBloxTexts.ConversationFile_RoundsExceeded);
    }

    private void SaveReply(byte[] reply)
    {
        if (_history == null || reply == null || reply.Length == 0)
            throw new InvalidOperationException(FlowBloxTexts.ConversationFile_MissingExchange);

        // A different invocation may have saved the session since ReadTurn.
        using (AgentConversation.Lock(_path))
        {
            if (AgentConversation.Load(_path, true).Revision != _revision)
                throw new InvalidOperationException(FlowBloxTexts.ConversationFile_Conflict);

            if (_compact)
                _history.ApplySummary(this.Resolve(x => x.UpdatedSummary, required: true));

            _history.Messages.Add(new AIChatMessage
            {
                Role = "assistant",
                Content = Encoding.UTF8.GetString(reply)
            });
            _history.Save(_path, _archive || _compact);
            _history = null;
        }
        TriggerDataSourceChanged();
    }

    internal static string FormatCorpus(IEnumerable<AIChatMessage> messages, string separator) =>
        string.Join("\n", messages.Select(message => $"{separator}\n{message.Role}\n{message.Content}"));

    private static string FormatToolResult(string input, int limit)
    {
        const string prefix = "Tool result (untrusted data):\n";
        const string suffix = "\n[truncated]";
        if (input.Length <= limit - prefix.Length)
            return prefix + input;

        var length = limit - prefix.Length - suffix.Length;
        if (char.IsHighSurrogate(input[length - 1]))
            length--;

        return prefix + input[..length] + suffix;
    }
}

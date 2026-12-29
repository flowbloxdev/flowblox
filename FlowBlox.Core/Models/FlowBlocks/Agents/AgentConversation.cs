using FlowBlox.Core.Models.FlowBlocks.AIRemote.Base;
using FlowBlox.Core.Models.FlowBlocks.AIRemote.Providers;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace FlowBlox.Core.Models.FlowBlocks.Agents;

internal sealed class AgentConversation
{
    public string Summary { get; set; } = string.Empty;
    public List<AIChatMessage> Messages { get; set; } = [];
    public int Round { get; set; }
    public Guid Revision { get; set; }

    internal static AgentConversation Load(string path, bool resume)
    {
        if (!resume || !File.Exists(path))
            return new AgentConversation();

        return System.Text.Json.JsonSerializer.Deserialize<AgentConversation>(File.ReadAllText(path))
            ?? throw new InvalidDataException("Invalid conversation history.");
    }

    internal static FileStream Lock(string path)
    {
        return new FileStream(path + ".lock", FileMode.OpenOrCreate, 
            FileAccess.Write, 
            FileShare.None, 
            1, 
            FileOptions.DeleteOnClose);
    }

    internal void Save(string path, bool archive)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Revision = Guid.NewGuid();
            File.WriteAllText(temporary, System.Text.Json.JsonSerializer.Serialize(this));
            if (archive && File.Exists(path))
                File.Replace(temporary, path, path + "." + Guid.NewGuid().ToString("N") + ".bak");
            else
                File.Move(temporary, path, true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    internal bool NeedsSummary(int threshold)
    {
        if (threshold <= 0 || Messages.Count < 3)
            return false;

        var messageCharacters = Messages.Sum(message => (long)message.Content.Length);
        var totalCharacters = Summary.Length + messageCharacters;
        return totalCharacters >= threshold;
    }

    internal void ApplySummary(string notes)
    {
        if (string.IsNullOrWhiteSpace(notes) || Messages.Count < 3)
            throw new InvalidDataException(FlowBloxTexts.ConversationFile_MissingExchange);

        Summary = notes;
        Messages.RemoveRange(0, Messages.Count - 2);
    }

    internal string GetQuery(string question, bool isTool)
    {
        var first = Messages.FirstOrDefault()?.Content ?? question;
        var query = first == question ? question : $"Initial question: {first}\nCurrent question: {question}";
        if (isTool && Messages.LastOrDefault()?.Content is string text && text.TrimStart().StartsWith('{'))
        {
            try
            {
                var reply = JObject.Parse(text);
                if (reply["currentTargets"] is JArray { Count: > 0 } goals)
                    query += "\nOpen goals: " + goals.ToString(Formatting.None);
                else if (reply["toolCalls"]?.First is JObject call)
                    query += "\nOpen goals: " + call.ToString(Formatting.None);
            }
            catch (JsonException)
            {
                // Older conversations may contain plain text instead of structured replies.
            }
        }
        return query;
    }

    internal static JObject Parse(string text)
    {
        if (DeepSeekDsmlInstructionParser.ParseJsonOrDsml(text, out _) is not JObject reply)
            throw new InvalidDataException("Expected a JSON object.");

        // Some models omit the flag for an otherwise unambiguous single tool request.
        if (reply["final"] == null && reply["toolCalls"] is JArray { Count: 1 } && reply["assistantMessage"] == null)
            reply["final"] = false;

        if (reply["final"]?.Type != JTokenType.Boolean)
            throw new InvalidDataException("Expected a boolean final flag.");

        var final = reply.Value<bool>("final");
        if (reply["toolCalls"] != null && reply["toolCalls"] is not JArray)
            throw new InvalidDataException("Expected an array of tool calls.");

        var calls = reply["toolCalls"] as JArray ?? [];
        if (final)
        {
            if (calls.Count != 0 || string.IsNullOrWhiteSpace(reply.Value<string>("assistantMessage")))
                throw new InvalidDataException("A final response requires a message and no tool calls.");
        }
        else if (calls.Count != 1 || calls[0] is not JObject ||
            string.IsNullOrWhiteSpace(calls[0].Value<string>("toolName")) ||
            calls[0]["arguments"] is not JObject)
        {
            throw new InvalidDataException("Expected one tool call with an arguments object.");
        }

        reply["answerExpected"] ??= false;
        if (reply["answerExpected"]?.Type != JTokenType.Boolean || (!final && reply.Value<bool>("answerExpected")))
            throw new InvalidDataException("Only a final response may request user input.");

        return reply;
    }
}

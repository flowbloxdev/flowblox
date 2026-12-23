using System.Text;
using System.Text.RegularExpressions;
using FlowBlox.Core.Models.Components.Knowledge.VectorStores;
using Lucene.Net.Analysis.Shingle;
using Lucene.Net.Analysis.Standard;
using Lucene.Net.Analysis.TokenAttributes;
using Lucene.Net.Analysis.Util;
using Lucene.Net.Util;

namespace FlowBlox.Core.Util.Knowledge.Retrieval;

internal static class KnowledgeContextRetrieval
{
    internal const double DefaultMinimumRelativeSourceScore = 0.75;
    private const double SourceMetadataWeight = 0.5;
    private const double AdjacentTermBoost = 3;

    private static readonly StandardAnalyzer TextAnalyzer = new(
        LuceneVersion.LUCENE_48,
        new CharArraySet(LuceneVersion.LUCENE_48, 0, ignoreCase: false));

    internal static IReadOnlyList<KnowledgeSearchPassage> Search(
        IReadOnlyList<KnowledgeSearchChunk> chunks,
        string question,
        int topK,
        KnowledgeContextMode mode,
        int maximumOverlap,
        CancellationToken cancellationToken,
        int maxContextCharacters = 16000,
        double minimumRelativeSourceScore = DefaultMinimumRelativeSourceScore)
    {
        var maximum = mode switch
        {
            KnowledgeContextMode.Compact => 2000,
            KnowledgeContextMode.Detailed => 6000,
            _ => 4000
        };
        var passages = new List<KnowledgeSearchPassage>();
        var documents = new Dictionary<string, (Dictionary<string, int> Content, Dictionary<string, int> Metadata)>(StringComparer.Ordinal);
        foreach (var source in chunks.GroupBy(chunk => chunk.SourceId, StringComparer.Ordinal))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var ordered = source.OrderBy(chunk => chunk.Index).ToArray();
            var document = new StringBuilder();
            foreach (var chunk in ordered)
                AppendWithoutOverlap(document, chunk.Text, maximumOverlap);

            documents[source.Key] = (AnalyzeText(document.ToString()), TokenizeIdentifiers(ordered[0].Title + "\n" + source.Key));
            for (var index = 0; index < ordered.Length; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ordered[index].IsCandidate)
                    passages.Add(Expand(ordered, index, maximum, maximumOverlap));
            }
        }

        var textTerms = AnalyzeText(question).Keys.ToArray();
        var termWeights = CalculateChunkTermWeights(chunks, textTerms, cancellationToken);
        var metadataTerms = TokenizeIdentifiers(question).Keys.Where(term => term.Length > 2).ToArray();
        var lexicalScores = ScoreTerms(passages.Select(passage => AnalyzeText(passage.Text)).ToArray(), textTerms, termWeights);
        var sourceIds = documents.Keys.ToArray();
        var documentScores = ScoreTerms(sourceIds.Select(source => documents[source].Content).ToArray(), textTerms, termWeights);
        var metadataScores = ScoreTerms(sourceIds.Select(source => documents[source].Metadata).ToArray(), metadataTerms);
        var sourceScores = sourceIds.Select((source, index) => (source, index))
            .ToDictionary(
                item => item.source,
                item => (Content: documentScores[item.index], Metadata: metadataScores[item.index]),
                StringComparer.Ordinal);
        var maximumLexical = lexicalScores.DefaultIfEmpty().Max();
        var maximumDocument = passages.Select(passage => sourceScores[passage.Match.SourceId].Content).DefaultIfEmpty().Max();
        var maximumMetadata = passages.Select(passage => sourceScores[passage.Match.SourceId].Metadata).DefaultIfEmpty().Max();
        var lexicalWeight = maximumLexical > 0 ? 0.3 / maximumLexical : 0;
        var metadataWeight = maximumMetadata > 0 ? SourceMetadataWeight : 0;
        for (var index = 0; index < passages.Count; index++)
        {
            var passage = passages[index];
            var sourceScore = sourceScores[passage.Match.SourceId];
            var contentScore = maximumDocument > 0
                ? 0.4 * passage.Match.Similarity
                    + lexicalWeight * lexicalScores[index]
                    + 0.3 * sourceScore.Content / maximumDocument
                : passage.Match.Similarity;
            var metadataScore = maximumMetadata > 0 ? sourceScore.Metadata / maximumMetadata : 0;
            passage.RankScore = (1 - metadataWeight) * contentScore + metadataWeight * metadataScore;
        }

        if (minimumRelativeSourceScore > 0 && (maximumDocument > 0 || maximumMetadata > 0))
        {
            // Compare sources by their strongest passage so weaker neighbors in a relevant source remain available.
            var bestScore = passages.Max(passage => passage.RankScore);
            var minimumScore = Math.Min(bestScore, bestScore * minimumRelativeSourceScore);
            var relevantSources = passages.Where(passage => passage.RankScore >= minimumScore)
                .Select(passage => passage.Match.SourceId)
                .ToHashSet(StringComparer.Ordinal);
            passages.RemoveAll(passage => !relevantSources.Contains(passage.Match.SourceId));
        }

        var selected = new List<KnowledgeSearchPassage>();
        var characters = 0;
        foreach (var passage in passages.OrderByDescending(passage => passage.RankScore)
            .ThenBy(passage => passage.Match.SourceId, StringComparer.Ordinal)
            .ThenBy(passage => passage.Match.Index))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (selected.Any(previous => Overlaps(previous, passage)))
                continue;

            // Keep the highest ranked evidence intact rather than cutting a table or schema to fill the budget.
            if (characters + passage.Text.Length > maxContextCharacters)
                break;

            selected.Add(passage);
            characters += passage.Text.Length;
            if (selected.Count >= topK)
                break;
        }

        return selected;
    }

    private static KnowledgeSearchPassage Expand(KnowledgeSearchChunk[] chunks, int anchor, int maximum, int maximumOverlap)
    {
        var first = anchor > 0 && chunks[anchor - 1].Index == chunks[anchor].Index - 1 ? anchor - 1 : anchor;
        if (first < anchor && chunks[first].Text.Length + chunks[anchor].Text.Length > maximum)
            first = anchor;

        var text = new StringBuilder();
        var last = first;
        for (var index = first; index < chunks.Length; index++)
        {
            if (index > first && chunks[index].Index != chunks[index - 1].Index + 1)
                break;

            var content = chunks[index].Text;
            var overlap = FindOverlap(text, content, maximumOverlap);
            // Always retain the complete matched chunk, even when it exceeds this mode's context window.
            if (index > anchor && text.Length + content.Length - overlap > maximum)
                break;

            text.Append(content.AsSpan(overlap));
            last = index;
        }

        return new KnowledgeSearchPassage
        {
            Match = chunks[anchor],
            Text = text.ToString(),
            FirstIndex = chunks[first].Index,
            LastIndex = chunks[last].Index
        };
    }

    private static bool Overlaps(KnowledgeSearchPassage left, KnowledgeSearchPassage right)
    {
        if (left.Match.SourceId != right.Match.SourceId)
            return false;

        var overlap = Math.Min(left.LastIndex, right.LastIndex) - Math.Max(left.FirstIndex, right.FirstIndex) + 1;
        return overlap > 0.25 * Math.Min(left.LastIndex - left.FirstIndex + 1, right.LastIndex - right.FirstIndex + 1);
    }

    private static void AppendWithoutOverlap(StringBuilder text, string content, int maximumOverlap)
    {
        text.Append(content.AsSpan(FindOverlap(text, content, maximumOverlap)));
    }

    private static int FindOverlap(StringBuilder text, string content, int maximumOverlap)
    {
        for (var length = Math.Min(maximumOverlap, Math.Min(text.Length, content.Length)); length > 0; length--)
        {
            var matches = true;
            for (var index = 0; index < length; index++)
            {
                if (text[text.Length - length + index] == content[index])
                    continue;

                matches = false;
                break;
            }

            if (matches)
                return length;
        }

        return 0;
    }

    private static Dictionary<string, int> AnalyzeText(string text)
    {
        var frequencies = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var term in AnalyzeTextTokens(text))
            frequencies[term] = frequencies.GetValueOrDefault(term) + 1;

        return frequencies;
    }

    private static IEnumerable<string> AnalyzeTextTokens(string text)
    {
        using var tokens = new ShingleFilter(TextAnalyzer.GetTokenStream(string.Empty, text), 2);
        var termAttribute = tokens.AddAttribute<ICharTermAttribute>();
        tokens.Reset();
        while (tokens.IncrementToken())
            yield return termAttribute.ToString();

        tokens.End();
    }

    private static Dictionary<string, int> TokenizeIdentifiers(string text)
    {
        // Keep identifiers intact and also expose their words: ADR-Info/ADRInfo and InsertPERSON/PERSON.
        var original = Regex.Replace(text, @"(?<=\w)-(?=\w)", string.Empty);
        var separated = Regex.Replace(text, @"(\p{Ll})(\p{Lu})", "$1 $2");
        separated = Regex.Replace(separated, @"(\p{Lu})(\p{Lu}\p{Ll})", "$1 $2");
        var frequencies = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(original + " " + separated, @"[\p{L}\p{N}]+"))
        {
            var term = match.Value.ToLowerInvariant();
            frequencies[term] = frequencies.GetValueOrDefault(term) + 1;
        }

        return frequencies;
    }

    private static Dictionary<string, double> CalculateChunkTermWeights(
        IReadOnlyList<KnowledgeSearchChunk> chunks,
        string[] terms,
        CancellationToken cancellationToken)
    {
        var frequencies = terms.ToDictionary(term => term, _ => 0, StringComparer.Ordinal);
        if (frequencies.Count == 0)
            return new Dictionary<string, double>(StringComparer.Ordinal);

        foreach (var chunk in chunks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var matches = AnalyzeTextTokens(chunk.Text).Where(frequencies.ContainsKey).Distinct(StringComparer.Ordinal);
            foreach (var term in matches)
                frequencies[term]++;
        }

        return frequencies.ToDictionary(
            item => item.Key, item => InverseDocumentFrequency(chunks.Count, item.Value), StringComparer.Ordinal);
    }

    private static double InverseDocumentFrequency(int count, int frequency) =>
        Math.Log(1 + (count - frequency + 0.5) / (frequency + 0.5));

    private static double[] ScoreTerms(
        IReadOnlyList<Dictionary<string, int>> documents,
        string[] terms,
        IReadOnlyDictionary<string, double>? termWeights = null)
    {
        var scores = new double[documents.Count];
        if (documents.Count == 0)
            return scores;

        var lengths = documents.Select(document => document.Values.Sum()).ToArray();
        var averageLength = Math.Max(1, lengths.Average());
        foreach (var term in terms)
        {
            var idf = termWeights != null
                ? termWeights[term]
                : InverseDocumentFrequency(documents.Count, documents.Count(document => document.ContainsKey(term)));
            var boost = term.Contains(' ') ? AdjacentTermBoost : 1;
            for (var index = 0; index < documents.Count; index++)
            {
                var count = documents[index].GetValueOrDefault(term);
                if (count > 0)
                    scores[index] += boost * idf * count * 2.2 / (count + 1.2 * (0.25 + 0.75 * lengths[index] / averageLength));
            }
        }

        return scores;
    }
}

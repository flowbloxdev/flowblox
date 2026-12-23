using System.Text.RegularExpressions;
using FlowBlox.SequenceDetection.Data;
using FlowBlox.SequenceDetection.Model;
using FlowBlox.SequenceDetection.Util;

namespace FlowBlox.SequenceDetection
{
    public class SequenceDetectionService
    {
        private static SequenceDetectionService? _instance;

        private SequenceDetectionService() 
        {
            
        }

        public static SequenceDetectionService Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new SequenceDetectionService();
                return _instance;
            }
        }

        public SequenceDetectionPattern? Detect(SequenceDetectionInputData targetData)
        {
            if (targetData.Entries == null)
                throw new InvalidOperationException("The target data mus have entries.");

            List<Task<SequenceDetectionPattern?>> tasks = new List<Task<SequenceDetectionPattern?>>();
            var cancellationToken = new CancellationTokenSource();
            if (targetData.Timeout > 0)
                cancellationToken.CancelAfter(TimeSpan.FromSeconds(targetData.Timeout));
            foreach (var entry in targetData.Entries)
            {
                IEnumerable<SequenceDetectionInputEntry> otherEntries = targetData.Entries.Except([entry]);

                if (string.IsNullOrEmpty(entry.Match))
                    throw new ArgumentException("Match must not be null or empty");
                if (string.IsNullOrEmpty(entry.Content))
                    throw new ArgumentException("Content must not be null or empty");
                if (entry.Count == 0)
                    throw new ArgumentException("Count must be greater than zero.");

                var regex = new Regex(RegexUtil.ExcapeRegexValue(entry.Match));
                var matchCollection = regex.Matches(entry.Content);
                Diagnostics.SequenceDetectionTraceWriter.Write(
                    $"Match '{entry.Match}': {matchCollection.Count} candidate occurrence(s), expected result count {entry.Count}.");
                foreach (Match match in matchCollection)
                {
                    Diagnostics.SequenceDetectionTraceWriter.Write($"Starting occurrence at index {match.Index}.");
                    tasks.Add(Task.Run(() =>
                    {
                        var adjustableMatch = new AdjustableMatch(match.Value, match.Index, match.Length);
                        var scanner = new SequenceDetectionScanner(otherEntries, cancellationToken);
                        var pattern = scanner.FindPatternForMockup(entry.Content, adjustableMatch, entry.Count);
                        if (pattern == null)
                            return null;

                        // The right number of results can still come from the wrong part of the document.
                        var matchesExamples = targetData.Entries.All(example =>
                            SequenceSearch.Instance.MatchesExample(example, pattern));
                        if (!matchesExamples)
                            return null;

                        if (entry.Count > 1 && !pattern!.HasIterationTerminationSequence)
                            return null;

                        return pattern;
                    }));
                }
            }

            while (tasks.Count > 0)
            {
                var completedTaskIndex = Task.WaitAny(tasks.ToArray());
                var completedTask = tasks[completedTaskIndex];
                tasks.RemoveAt(completedTaskIndex);

                var pattern = completedTask.GetAwaiter().GetResult();
                if (pattern == null)
                {
                    Diagnostics.SequenceDetectionTraceWriter.Write("Occurrence rejected without a pattern.");
                    continue;
                }

                cancellationToken.Cancel();
                return pattern;
            }

            return null;
        }
    }
}

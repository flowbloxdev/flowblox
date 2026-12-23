namespace FlowBlox.Core.Util.Knowledge.ContextSelection;

internal static class ContextTokenWindows
{
    internal static int Advance(int count) => Math.Max(1, count - Math.Min(128, count / 4));

    internal static double? ScorePassage(
        int tokenCount,
        int maximumContextTokens,
        bool allowOverlap,
        Func<int, int, double> score,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (maximumContextTokens <= 0)
            return null;

        // Use the entire passage whenever it fits the model. The actual input is never padded to the limit.
        if (tokenCount <= maximumContextTokens)
            return score(0, tokenCount);

        if (!allowOverlap)
            return null;

        // Any relevant window is sufficient to keep a repeated passage.
        var maximumScore = 0d;
        var offset = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var count = Math.Min(maximumContextTokens, tokenCount - offset);
            maximumScore = Math.Max(maximumScore, score(offset, count));
            if (offset + count == tokenCount)
                return maximumScore;

            offset += Advance(count);
        }
    }
}

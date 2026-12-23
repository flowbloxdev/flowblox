using System.Security.Cryptography;
using System.Text;

namespace FlowBlox.Core.Util.Knowledge.ContextSelection;

internal sealed class ContextWindowScoreCache
{
    private readonly Dictionary<string, double> _scores = new(StringComparer.Ordinal);
    private readonly object _sync = new();

    internal double GetOrAdd(
        string model,
        string prompt,
        string window,
        int maximumTokens,
        Func<double> evaluate,
        CancellationToken cancellationToken)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        Append(hash, model);
        Append(hash, prompt);
        Append(hash, window);
        hash.AppendData(BitConverter.GetBytes(maximumTokens));
        var key = Convert.ToHexString(hash.GetHashAndReset());

        lock (_sync)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_scores.TryGetValue(key, out var score))
                return score;

            score = evaluate();
            cancellationToken.ThrowIfCancellationRequested();
            _scores.Add(key, score);
            return score;
        }
    }

    private static void Append(IncrementalHash hash, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        hash.AppendData(BitConverter.GetBytes(bytes.Length));
        hash.AppendData(bytes);
    }
}

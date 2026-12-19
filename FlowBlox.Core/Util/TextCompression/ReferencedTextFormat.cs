using System.Globalization;
using System.Text;

namespace FlowBlox.Core.Util.TextCompression;

internal static class ReferencedTextFormat
{
    internal const string Magic = "TEXT-COMPRESSION/1\n";
    private const string Instructions = "References insert their block at that position. Each occurrence applies to its own surrounding source.";

    internal static string FindUnusedPrefix(string text)
    {
        var prefix = "[[ref:";
        while (text.Contains(prefix, StringComparison.Ordinal))
            prefix += "_";

        return prefix;
    }

    internal static string Marker(string prefix, int identifier)
    {
        return prefix + identifier.ToString(CultureInfo.InvariantCulture) + "]]\n";
    }

    internal static string Encode(string content, string prefix, IReadOnlyList<string> blocks)
    {
        var result = new StringBuilder(Magic);
        result.Append("Prefix: ").Append(prefix).Append('\n');
        result.Append(Instructions).Append('\n');
        result.Append("Blocks: ").Append(blocks.Count.ToString(CultureInfo.InvariantCulture)).Append('\n');
        for (var index = 0; index < blocks.Count; index++)
        {
            var block = blocks[index];
            result.Append("Block ").Append((index + 1).ToString(CultureInfo.InvariantCulture))
                .Append(": ").Append(block.Length.ToString(CultureInfo.InvariantCulture)).Append('\n');
            result.Append(block).Append('\n');
        }

        return result.Append("Text:\n").Append(content).ToString();
    }

    internal static string KeepOriginal(string text)
    {
        if (!text.StartsWith(Magic, StringComparison.Ordinal))
            return text;

        return Magic + "Literal: " + text.Length.ToString(CultureInfo.InvariantCulture) + "\n" + text;
    }

    internal static string Decompress(string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        cancellationToken.ThrowIfCancellationRequested();
        if (!text.StartsWith(Magic, StringComparison.Ordinal))
            return text;

        var cursor = Magic.Length;
        var firstLine = ReadLine(text, ref cursor);
        if (firstLine.StartsWith("Literal: ", StringComparison.Ordinal))
        {
            var length = ReadNumber(firstLine, "Literal: ");
            if (length != text.Length - cursor)
                throw new InvalidDataException("Invalid literal text length.");

            return text[cursor..];
        }

        const string prefixHeader = "Prefix: ";
        if (!firstLine.StartsWith(prefixHeader, StringComparison.Ordinal))
            throw new InvalidDataException("Missing text reference prefix.");

        var prefix = firstLine[prefixHeader.Length..];
        if (!prefix.StartsWith("[[ref:", StringComparison.Ordinal) || prefix[6..].Any(value => value != '_'))
            throw new InvalidDataException("Invalid text reference prefix.");

        if (ReadLine(text, ref cursor) != Instructions)
            throw new InvalidDataException("Invalid text compression header.");

        var blockCount = ReadNumber(ReadLine(text, ref cursor), "Blocks: ");
        if (blockCount > text.Length - cursor)
            throw new InvalidDataException("Invalid text block count.");

        var blocks = new List<string>();
        for (var index = 1; index <= blockCount; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var length = ReadNumber(ReadLine(text, ref cursor), "Block " + index.ToString(CultureInfo.InvariantCulture) + ": ");
            if (length >= text.Length - cursor || text[cursor + length] != '\n')
                throw new InvalidDataException("Invalid text block length.");

            var block = text.Substring(cursor, length);
            if (block.Contains(prefix, StringComparison.Ordinal))
                throw new InvalidDataException("Nested text references are not supported.");

            blocks.Add(block);
            cursor += length + 1;
        }

        if (ReadLine(text, ref cursor) != "Text:")
            throw new InvalidDataException("Missing compressed text body.");

        var result = new StringBuilder();
        while (cursor < text.Length)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var reference = text.IndexOf(prefix, cursor, StringComparison.Ordinal);
            if (reference < 0)
            {
                result.Append(text, cursor, text.Length - cursor);
                break;
            }

            result.Append(text, cursor, reference - cursor);
            var identifierStart = reference + prefix.Length;
            var referenceEnd = text.IndexOf("]]", identifierStart, StringComparison.Ordinal);
            if (referenceEnd < 0
                || !int.TryParse(text.AsSpan(identifierStart, referenceEnd - identifierStart), NumberStyles.None, CultureInfo.InvariantCulture, out var identifier)
                || identifier <= 0 || identifier > blocks.Count)
            {
                throw new InvalidDataException("Invalid text block reference.");
            }

            var block = blocks[identifier - 1];
            result.Append(block);
            cursor = referenceEnd + 2;
            if (cursor >= text.Length || text[cursor] != '\n')
                throw new InvalidDataException("Missing text reference line ending.");

            cursor++;
        }

        return result.ToString();
    }

    private static string ReadLine(string text, ref int cursor)
    {
        var end = text.IndexOf('\n', cursor);
        if (end < 0)
            throw new InvalidDataException("Truncated text compression header.");

        var line = text[cursor..end];
        cursor = end + 1;
        return line;
    }

    private static int ReadNumber(string line, string prefix)
    {
        if (!line.StartsWith(prefix, StringComparison.Ordinal)
            || !int.TryParse(line.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var value))
        {
            throw new InvalidDataException("Invalid text compression length or identifier.");
        }

        return value;
    }
}

using FlowBlox.Core.Constants;
namespace FlowBlox.Core.Util
{
    internal static class SqlStatementSafetyGuard
    {

        private static readonly HashSet<string> DestructiveKeywords = new(StringComparer.OrdinalIgnoreCase)
        {
            "DELETE",
            "DROP",
            "TRUNCATE"
        };

        public static void EnsureAllowed(string sqlStatement)
        {
            var allowDestructive = IsEnabled(OptionsConstants.SQLAllowDestructiveStatements);
            var allowUpdate = IsEnabled(OptionsConstants.SQLAllowUpdateStatements);
            if (allowDestructive && allowUpdate)
                return;

            foreach (var keyword in SqlUnquotedTokensReader.Read(sqlStatement))
            {
                if (!allowDestructive && DestructiveKeywords.Contains(keyword))
                    Reject(keyword, OptionsConstants.SQLAllowDestructiveStatements);
                if (!allowUpdate && string.Equals(keyword, "UPDATE", StringComparison.OrdinalIgnoreCase))
                    Reject(keyword, OptionsConstants.SQLAllowUpdateStatements);
            }
        }

        private static bool IsEnabled(string name) =>
            bool.TryParse(FlowBloxOptions.GetOptionInstance().GetOption(name)?.Value, out var enabled) && enabled;

        private static void Reject(string keyword, string option) => throw new NotSupportedException(
            $"SQL statement '{keyword.ToUpperInvariant()}' is disabled by application option '{option}'. " +
            "Enable this option manually in FlowBlox only when the operation is intended.");
    }
}

using System.Globalization;

namespace FlowBlox.Core.Util.Parsing
{
    public sealed class DateTimeParsingStrategy : ValueParsingStrategy<DateTime>
    {
        private readonly string _format;
        private readonly DateTimeStyles _styles;

        public DateTimeParsingStrategy(string format) : this(format, DateTimeStyles.None)
        {
        }

        public DateTimeParsingStrategy(string format, DateTimeStyles styles)
        {
            _format = format;
            _styles = styles;
        }

        public override DateTime Parse(string value)
        {
            if (DateTime.TryParseExact(value, _format, CultureInfo.InvariantCulture, _styles, out var result))
                return result;
            throw new FormatException($"Failed to convert value '{value}' to DateTime using format '{_format}'.");
        }
    }
}

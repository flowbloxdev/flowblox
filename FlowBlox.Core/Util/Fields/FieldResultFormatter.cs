using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using System.Globalization;

namespace FlowBlox.Core.Util.Fields
{
    public static class FieldResultFormatter
    {
        public static string FormatResult(FieldElement resultField, object value)
        {
            if (resultField == null)
                throw new ArgumentNullException(nameof(resultField));

            if (value == null)
                return string.Empty;

            var typeElement = resultField.FieldType;
            var efectiveFieldType = typeElement?.FieldType ?? FieldTypes.Text;
            return efectiveFieldType switch
            {
                FieldTypes.Integer => FormatInteger(value),
                FieldTypes.Long => FormatLong(value),
                FieldTypes.Float => FormatFloat(typeElement, value),
                FieldTypes.Double => FormatDouble(typeElement, value),
                FieldTypes.Boolean => FormatBoolean(value),
                FieldTypes.DateTime => FormatDateTime(resultField, value),
                FieldTypes.ByteArray => FormatByteArray(value),
                FieldTypes.Text => value.ToString(),
                _ => value.ToString()
            };
        }

        private static string FormatInteger(object value)
        {
            return Convert.ToInt32(value).ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatLong(object value)
        {
            return Convert.ToInt64(value).ToString(CultureInfo.InvariantCulture);
        }

        private static string FormatBoolean(object value)
        {
            return Convert.ToBoolean(value).ToString().ToLowerInvariant();
        }

        private static string FormatFloat(TypeElement typeElement, object value)
        {
            var format = typeElement.GetNumberFormat();
            return Convert.ToSingle(value).ToString(format);
        }

        private static string FormatDouble(TypeElement typeElement, object value)
        {
            var format = typeElement.GetNumberFormat();
            return Convert.ToDouble(value).ToString(format);
        }

        private static string FormatDateTime(FieldElement field, object value)
        {
            var typeElement = field.FieldType;
            if (typeElement == null)
                throw new InvalidOperationException("DateTime formatting requires a TypeElement configuration.");

            if (string.IsNullOrWhiteSpace(typeElement.DateFormat))
                throw new InvalidOperationException("Date format is not defined for the result field.");

            DateTime dt;
            if (value is DateTime dateTime)
            {
                dt = dateTime;
            }
            else
            {
                var styles = typeElement.GetDateTimeParsingStyles();
                if (styles == DateTimeStyles.None)
                {
                    dt = Convert.ToDateTime(value, CultureInfo.InvariantCulture);
                }
                else
                {
                    var text = Convert.ToString(value, CultureInfo.InvariantCulture);
                    if (!DateTime.TryParseExact(text, typeElement.DateFormat, CultureInfo.InvariantCulture, styles, out dt))
                        dt = DateTime.Parse(text, CultureInfo.InvariantCulture, styles);
                }
            }

            return dt.ToString(typeElement.DateFormat, CultureInfo.InvariantCulture);
        }

        private static string FormatByteArray(object value)
        {
            if (value is byte[] bytes)
                return Convert.ToBase64String(bytes);

            if (value is string text)
                return text;

            return value.ToString();
        }
    }
}

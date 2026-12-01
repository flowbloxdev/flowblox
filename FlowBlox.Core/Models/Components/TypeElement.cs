using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Models.Base;
using System.Globalization;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Util.Parsing;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using Newtonsoft.Json;

namespace FlowBlox.Core.Models.Components
{
    [Display(Name = "TypeElement_DisplayName", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    [FlowBloxUIGroup("Global_Groups_Default", 0, ControlAlignment.Top)]
    [FlowBloxUIGroup("TypeElement_Groups_DateTime", 5, ControlAlignment.Top)]
    public class TypeElement : FlowBloxReactiveObject, IValidatableObject
    {
        public TypeElement()
        {
            var culture = CultureInfo.CurrentCulture;
            DecimalSeparator = culture.NumberFormat.NumberDecimalSeparator;
            GroupSeparator = culture.NumberFormat.NumberGroupSeparator;
            DateFormat = GetDefaultDateTimeFormat(culture);
            IsNullable = true;
        }

        private static string GetDefaultDateTimeFormat(CultureInfo culture)
        {
            if (culture == null)
                culture = CultureInfo.InvariantCulture;

            var datePart = culture.DateTimeFormat.ShortDatePattern?.Trim();
            var timePart = culture.DateTimeFormat.LongTimePattern?.Trim();

            if (string.IsNullOrWhiteSpace(datePart) && string.IsNullOrWhiteSpace(timePart))
                return "o";

            if (string.IsNullOrWhiteSpace(datePart))
                return timePart;

            if (string.IsNullOrWhiteSpace(timePart))
                return datePart;

            return $"{datePart} {timePart}";
        }

        [Required]
        [Display(Name = "TypeElement_FieldType", ResourceType = typeof(FlowBloxTexts), Order = 1)]
        [FlowBloxUI(UISelectionButtons.None)]
        public FieldTypes FieldType { get; set; }

        [ActivationCondition(MemberName = nameof(FieldType), Value = FieldTypes.DateTime)]
        [ConditionallyRequired]
        [Display(Name = "TypeElement_DateFormat", ResourceType = typeof(FlowBloxTexts), GroupName = "TypeElement_Groups_DateTime", Order = 0)]
        [FlowBloxUI(UISelectionButtons.None, ToolboxCategory = nameof(FlowBloxToolboxCategory.Format))]
        public string DateFormat { get; set; }

        [ActivationCondition(MemberName = nameof(FieldType), Values = new object[] { FieldTypes.Float, FieldTypes.Double })]
        [ConditionallyRequired()]
        [Display(Name = "TypeElement_DecimalSeparator", ResourceType = typeof(FlowBloxTexts), Order = 3)]
        [FlowBloxUI(UISelectionButtons.None)]
        public string DecimalSeparator { get; set; }

        [ActivationCondition(MemberName = nameof(FieldType), Values = new object[] { FieldTypes.Float, FieldTypes.Double })]
        [ConditionallyRequired()]
        [Display(Name = "TypeElement_GroupSeparator", ResourceType = typeof(FlowBloxTexts), Order = 4)]
        [FlowBloxUI(UISelectionButtons.None)]
        public string GroupSeparator { get; set; }

        [ActivationCondition(MemberName = nameof(HasNullableInfo), Value = true)]
        [DependsOnProperty(MemberName = nameof(FieldType))]
        [Display(Name = "TypeElement_IsNullable", ResourceType = typeof(FlowBloxTexts), Order = 5)]
        [FlowBloxUI(UISelectionButtons.None)]
        public bool IsNullable { get; set; }

        [ActivationCondition(MemberName = nameof(FieldType), Value = FieldTypes.DateTime)]
        [Display(Name = "TypeElement_DateTimeRoundtripKind", Description = "TypeElement_DateTimeRoundtripKind_Tooltip",
            ResourceType = typeof(FlowBloxTexts), GroupName = "TypeElement_Groups_DateTime", Order = 1)]
        [FlowBloxUI(UISelectionButtons.None)]
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool DateTimeRoundtripKind { get; set; }

        [ActivationCondition(MemberName = nameof(FieldType), Value = FieldTypes.DateTime)]
        [Display(Name = "TypeElement_DateTimeAssumeLocal", Description = "TypeElement_DateTimeAssumeLocal_Tooltip",
            ResourceType = typeof(FlowBloxTexts), GroupName = "TypeElement_Groups_DateTime", Order = 2)]
        [FlowBloxUI(UISelectionButtons.None)]
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool DateTimeAssumeLocal { get; set; }

        [ActivationCondition(MemberName = nameof(FieldType), Value = FieldTypes.DateTime)]
        [Display(Name = "TypeElement_DateTimeAssumeUniversal", Description = "TypeElement_DateTimeAssumeUniversal_Tooltip",
            ResourceType = typeof(FlowBloxTexts), GroupName = "TypeElement_Groups_DateTime", Order = 3)]
        [FlowBloxUI(UISelectionButtons.None)]
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool DateTimeAssumeUniversal { get; set; }

        [ActivationCondition(MemberName = nameof(FieldType), Value = FieldTypes.DateTime)]
        [Display(Name = "TypeElement_DateTimeAdjustToUniversal", Description = "TypeElement_DateTimeAdjustToUniversal_Tooltip",
            ResourceType = typeof(FlowBloxTexts), GroupName = "TypeElement_Groups_DateTime", Order = 4)]
        [FlowBloxUI(UISelectionButtons.None)]
        [JsonProperty(DefaultValueHandling = DefaultValueHandling.Ignore)]
        public bool DateTimeAdjustToUniversal { get; set; }

        public DateTimeStyles GetDateTimeParsingStyles()
        {
            if (FieldType != FieldTypes.DateTime)
                return DateTimeStyles.None;

            var styles = DateTimeStyles.None;
            if (DateTimeRoundtripKind)
                styles |= DateTimeStyles.RoundtripKind;
            if (DateTimeAssumeLocal)
                styles |= DateTimeStyles.AssumeLocal;
            if (DateTimeAssumeUniversal)
                styles |= DateTimeStyles.AssumeUniversal;
            if (DateTimeAdjustToUniversal)
                styles |= DateTimeStyles.AdjustToUniversal;
            return styles;
        }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (FieldType != FieldTypes.DateTime)
                yield break;

            if (DateTimeRoundtripKind && (DateTimeAssumeLocal || DateTimeAssumeUniversal || DateTimeAdjustToUniversal))
            {
                yield return new ValidationResult(
                    FlowBloxResourceUtil.GetLocalizedString("TypeElement_DateTime_InvalidRoundtripCombination"),
                    [nameof(DateTimeRoundtripKind), nameof(DateTimeAssumeLocal), nameof(DateTimeAssumeUniversal), nameof(DateTimeAdjustToUniversal)]);
            }

            if (DateTimeAssumeLocal && DateTimeAssumeUniversal)
            {
                yield return new ValidationResult(
                    FlowBloxResourceUtil.GetLocalizedString("TypeElement_DateTime_InvalidAssumptionCombination"),
                    [nameof(DateTimeAssumeLocal), nameof(DateTimeAssumeUniversal)]);
            }
        }

        public FieldElement GetReferencedField()
        {
            return FlowBloxRegistryProvider.GetRegistry()
                .GetFieldElements()
                .FirstOrDefault(x => x.FieldType == this);
        }

        private bool IsFieldElementSet(out string value)
        {
            var fieldElement = GetReferencedField();
            value = FlowBloxFieldHelper.ReplaceFieldsInString(
                fieldElement?.StringValue,
                resolveVaultReferences: fieldElement?.IsUserInputField() == true);
            if (string.IsNullOrWhiteSpace(value))
            {
                if (HasNullableInfo && !IsNullable)
                    throw new InvalidOperationException(
                        $"No value set for field of type '{FieldType}'. The field is marked as non-nullable.");

                return false;
            }

            return true;
        }

        [JsonIgnore]
        public bool? ValueBoolean
        {
            get
            {
                if (!IsFieldElementSet(out string value))
                    return default;

                if (FieldType != FieldTypes.Boolean)
                    return default;

                if (bool.TryParse(value.Trim(), out bool result))
                    return result;

                throw new FormatException($"Failed to convert value '{value}' to boolean.");
            }
        }

        public IValueParsingStrategy GetSpecialParsingStrategy()
        {
            switch (FieldType)
            {
                case FieldTypes.DateTime: return CreateDateTimeParsingStrategy();
                case FieldTypes.Float: return new FloatParsingStrategy(GetNumberFormat());
                case FieldTypes.Double: return new DoubleParsingStrategy(GetNumberFormat());
                default: return null;
            }
        }

        /// <summary>
        /// Parses a not-yet-applied dataset value with this field's date format, number separators and nullability.
        /// Field-bound Value properties retain their existing behavior.
        /// </summary>
        internal object ParseDatasetValue(string rawValue)
        {
            var value = FlowBloxFieldHelper.ReplaceFieldsInString(rawValue);
            if (FieldType == FieldTypes.Text)
                return value;
            if (string.IsNullOrWhiteSpace(value))
            {
                if (HasNullableInfo && !IsNullable)
                    throw new InvalidOperationException($"No value set for field of type '{FieldType}'. The field is marked as non-nullable.");
                return FieldType == FieldTypes.ByteArray ? Array.Empty<byte>() : null;
            }

            return FieldType switch
            {
                FieldTypes.Boolean => bool.Parse(value.Trim()),
                FieldTypes.Integer => int.Parse(value, CultureInfo.InvariantCulture),
                FieldTypes.Long => long.Parse(value, CultureInfo.InvariantCulture),
                FieldTypes.Float or FieldTypes.Double or FieldTypes.DateTime => GetSpecialParsingStrategy().Parse(value),
                FieldTypes.ByteArray => Convert.FromBase64String(value),
                _ => value
            };
        }

        private DateTimeParsingStrategy CreateDateTimeParsingStrategy()
        {
            var styles = GetDateTimeParsingStyles();
            return new DateTimeParsingStrategy(DateFormat, styles);
        }

        public NumberFormatInfo GetNumberFormat()
        {
            var referencedField = GetReferencedField();
            var fieldInfo = referencedField != null ? $" (for field '{referencedField}')" : string.Empty;

            if (string.IsNullOrWhiteSpace(DecimalSeparator))
                throw new InvalidOperationException($"Decimal separator is not defined{fieldInfo}.");

            if (string.IsNullOrWhiteSpace(GroupSeparator))
                throw new InvalidOperationException($"Group separator is not defined{fieldInfo}.");

            return new NumberFormatInfo
            {
                NumberDecimalSeparator = DecimalSeparator,
                NumberGroupSeparator = GroupSeparator
            };
        }

        [JsonIgnore]
        public int? ValueInteger
        {
            get
            {
                if (!IsFieldElementSet(out string value))
                    return default;

                if (FieldType != FieldTypes.Integer)
                    return default;

                if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result))
                    return result;

                throw new FormatException($"Failed to convert value '{value}' to integer.");
            }
        }

        [JsonIgnore]
        public long? ValueLong
        {
            get
            {
                if (!IsFieldElementSet(out string value))
                    return default;

                if (FieldType != FieldTypes.Long)
                    return default;

                if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long result))
                    return result;

                throw new FormatException($"Failed to convert value '{value}' to long.");
            }
        }

        [JsonIgnore]
        public float? ValueFloat
        {
            get
            {
                if (!IsFieldElementSet(out string value))
                    return default;

                if (FieldType != FieldTypes.Float)
                    return default;

                return new FloatParsingStrategy(GetNumberFormat()).Parse(value);
            }
        }

        [JsonIgnore]
        public double? ValueDouble
        {
            get
            {
                if (!IsFieldElementSet(out string value))
                    return default;

                if (FieldType != FieldTypes.Double)
                    return default;

                return new DoubleParsingStrategy(GetNumberFormat()).Parse(value);
            }
        }

        [JsonIgnore]
        public DateTime? ValueDateTime
        {
            get
            {
                if (!IsFieldElementSet(out string value))
                    return default;

                if (FieldType != FieldTypes.DateTime)
                    return default;

                return CreateDateTimeParsingStrategy().Parse(value);
            }
        }

        [JsonIgnore]
        public byte[] ValueByteArray
        {
            get
            {
                if (!IsFieldElementSet(out string value))
                    return [];

                if (FieldType != FieldTypes.ByteArray)
                    return default;

                try
                {
                    return Convert.FromBase64String(value);
                }
                catch (FormatException)
                {
                    throw new FormatException($"Failed to convert value '{value}' to byte array (Base64 expected).");
                }
            }
        }

        [JsonIgnore]
        public bool HasNullableInfo
        {
            get
            {
                return
                    FieldType == FieldTypes.Integer ||
                    FieldType == FieldTypes.Long ||
                    FieldType == FieldTypes.Float ||
                    FieldType == FieldTypes.Double ||
                    FieldType == FieldTypes.Boolean ||
                    FieldType == FieldTypes.DateTime;
            }
        }

        public override string ToString()
        {
            var typeName = FieldType.GetDisplayName();
            string details = string.Empty;

            switch (FieldType)
            {
                case FieldTypes.DateTime:
                    details = $" (Format: {DateFormat ?? "n/a"})";
                    break;
                case FieldTypes.Double:
                case FieldTypes.Float:
                    details = $" (Decimal: '{DecimalSeparator ?? "n/a"}', Group: '{GroupSeparator ?? "n/a"}')";
                    break;
            }

            string nullableInfo = HasNullableInfo
                ? $" (Nullable: {IsNullable.ToString().ToLowerInvariant()})"
                : string.Empty;

            return $"{typeName}{details}{nullableInfo}";
        }
    }
}


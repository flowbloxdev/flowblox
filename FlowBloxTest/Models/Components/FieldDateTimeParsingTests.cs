using System.ComponentModel.DataAnnotations;
using System.Globalization;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Additions;
using FlowBlox.Core.Models.FlowBlocks.Calculation;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Validations;
using Newtonsoft.Json;

namespace FlowBloxTest.Models.Components;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class FieldDateTimeParsingTests
{
    private const string UtcText = "2026-11-30T23:30:00.0000000Z";
    private FlowBloxProject _project = null!;
    private IDisposable _scope = null!;

    [TestInitialize]
    public void Initialize()
    {
        _project = new FlowBloxProject();
        _scope = FlowBloxRegistryProvider.BeginScopedRegistry(_project.FlowBloxRegistry);
    }

    [TestCleanup]
    public void Cleanup() => _scope.Dispose();

    [TestMethod]
    public void LegacyFieldWithoutFlags_RetainsPreviousValueAndFormattingBehavior()
    {
        var field = JsonConvert.DeserializeObject<FieldElement>("""
            {"Name":"Timestamp","UserField":true,"UserFieldType":"Memory",
             "FieldType":{"FieldType":"DateTime","DateFormat":"o"},
             "StringValue":"2026-11-30T23:30:00.0000000Z"}
            """)!;
        _project.FlowBloxRegistry.Register(field);
        var expected = DateTime.ParseExact(UtcText, "o", CultureInfo.InvariantCulture, DateTimeStyles.None);
        var actual = (DateTime)field.Value;

        Assert.AreEqual(expected.Ticks, actual.Ticks);
        Assert.AreEqual(expected.Kind, actual.Kind);
        Assert.AreEqual(
            Convert.ToDateTime(UtcText, CultureInfo.InvariantCulture).ToString("o", CultureInfo.InvariantCulture),
            FieldResultFormatter.FormatResult(field, UtcText));
    }

    [TestMethod]
    public void StandaloneType_PreservesUtcWithoutARegisteredField()
    {
        var type = new TypeElement
        {
            FieldType = FieldTypes.DateTime,
            DateFormat = "o",
            DateTimeRoundtripKind = true
        };
        var restored = JsonConvert.DeserializeObject<TypeElement>(JsonConvert.SerializeObject(type))!;

        var value = (DateTime)restored.GetSpecialParsingStrategy().Parse(UtcText);

        Assert.AreEqual(DateTimeKind.Utc, value.Kind);
        Assert.AreEqual(new DateTime(2026, 11, 30, 23, 30, 0, DateTimeKind.Utc), value);
    }

    [TestMethod]
    public void SerializedUtcPreservation_AppliesToValueComparisonAndResultFormatting()
    {
        var configured = new FieldElement(FieldTypes.DateTime)
        {
            Name = "Timestamp",
            UserField = true,
            UserFieldType = UserFieldTypes.Memory,
            StringValue = UtcText
        };
        configured.FieldType.DateFormat = "o";
        configured.FieldType.DateTimeRoundtripKind = true;
        var restored = JsonConvert.DeserializeObject<FieldElement>(JsonConvert.SerializeObject(configured))!;
        _project.FlowBloxRegistry.Register(restored);

        var actual = (DateTime)restored.Value;
        Assert.AreEqual(DateTimeKind.Utc, actual.Kind);
        Assert.AreEqual(new DateTime(2026, 11, 30, 23, 30, 0, DateTimeKind.Utc), actual);
        Assert.AreEqual(UtcText, FieldResultFormatter.FormatResult(restored, UtcText));
        Assert.IsTrue(new FieldLogicalComparisonCondition
        {
            FieldElement = restored,
            Operator = ComparisonOperator.Equals,
            Value = UtcText
        }.Check());
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void ZoneAssumptionAndUtcConversion_ApplyToFieldValuesAndTheirComparisons(bool assumeLocal)
    {
        var field = Field("2026-01-10 09:00:00", "yyyy-MM-dd HH:mm:ss");
        field.FieldType.DateTimeAssumeLocal = assumeLocal;
        field.FieldType.DateTimeAssumeUniversal = !assumeLocal;
        field.FieldType.DateTimeAdjustToUniversal = true;
        var expected = new DateTime(2026, 1, 10, 9, 0, 0, assumeLocal ? DateTimeKind.Local : DateTimeKind.Utc).ToUniversalTime();
        var actual = (DateTime)field.Value;

        Assert.AreEqual(DateTimeKind.Utc, actual.Kind);
        Assert.AreEqual(expected.Ticks, actual.Ticks);
        Assert.AreEqual(expected.ToString(field.FieldType.DateFormat, CultureInfo.InvariantCulture),
            FieldResultFormatter.FormatResult(field, field.StringValue));
        Assert.IsTrue(new FieldLogicalComparisonCondition
        {
            FieldElement = field,
            Operator = ComparisonOperator.Equals,
            Value = "2026-01-10 09:00:00"
        }.Check());
    }

    [TestMethod]
    public void ScalarDateTimeReference_PreservesConfiguredUtcKind()
    {
        var field = Field(UtcText, "o");
        field.FieldType.DateTimeRoundtripKind = true;
        var block = new DateTimeRangeDifferenceFlowBlock();
        block.SetPropertySelectedField(nameof(block.StartDate), field);

        var resolved = block.Resolve(owner => owner.StartDate)!.Value;

        Assert.AreEqual(DateTimeKind.Utc, resolved.Kind);
        Assert.AreEqual(new DateTime(2026, 11, 30, 23, 30, 0, DateTimeKind.Utc), resolved);
    }

    [TestMethod]
    [DataRow(true, true, false, false)]
    [DataRow(true, false, true, false)]
    [DataRow(true, false, false, true)]
    [DataRow(false, true, true, false)]
    public void ConflictingParsingOptions_AreRejectedByTypeValidation(
        bool roundtrip,
        bool local,
        bool universal,
        bool adjust)
    {
        var field = Field(UtcText, "o");
        field.FieldType.DateTimeRoundtripKind = roundtrip;
        field.FieldType.DateTimeAssumeLocal = local;
        field.FieldType.DateTimeAssumeUniversal = universal;
        field.FieldType.DateTimeAdjustToUniversal = adjust;
        var results = new List<ValidationResult>();

        Assert.IsFalse(Validator.TryValidateObject(field.FieldType, new ValidationContext(field.FieldType), results, true));
        Assert.IsTrue(results.Any(result => result.MemberNames.Any(member => member.StartsWith("DateTime", StringComparison.Ordinal))));
        Assert.IsTrue(FlowBloxComponentValidator.Validate(field).Any(message => message.StartsWith("[FieldType]", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void SwitchingToText_MakesStoredDateTimeOptionsInactive()
    {
        var field = Field(UtcText, "o");
        field.FieldType.DateTimeRoundtripKind = true;
        field.FieldType.DateTimeAssumeLocal = true;
        field.FieldType.FieldType = FieldTypes.Text;
        var results = new List<ValidationResult>();

        Assert.IsTrue(Validator.TryValidateObject(field.FieldType, new ValidationContext(field.FieldType), results, true));
        Assert.AreEqual(DateTimeStyles.None, field.FieldType.GetDateTimeParsingStyles());
        Assert.AreEqual(UtcText, field.Value);
    }

    private FieldElement Field(string text, string format)
    {
        var field = _project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.DateTime);
        field.FieldType.DateFormat = format;
        field.StringValue = text;
        return field;
    }
}

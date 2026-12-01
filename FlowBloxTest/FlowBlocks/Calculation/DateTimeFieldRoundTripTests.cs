using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Fields;

namespace FlowBloxTest.FlowBlocks.Calculation;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class DateTimeFieldRoundTripTests
{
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
    public void TableTimestampRoundTripPreservesUtcKindAndSubsecondBoundaries()
    {
        var field = _project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.DateTime);
        field.FieldType.DateFormat = "o";
        field.FieldType.DateTimeRoundtripKind = true;
        const string timestamp = "2026-11-03T12:34:56.1234567Z";

        field.StringValue = FieldResultFormatter.FormatResult(field, timestamp);
        var value = (DateTime)field.Value;

        Assert.AreEqual(timestamp, field.StringValue);
        Assert.AreEqual(DateTimeKind.Utc, value.Kind);
        Assert.AreEqual(new DateTime(2026, 11, 3, 12, 34, 56, DateTimeKind.Utc).AddTicks(1234567), value);
    }

    [TestMethod]
    public void TableTimestampUsesConfiguredDayMonthOrderBeforeInvariantFallback()
    {
        var field = _project.FlowBloxRegistry.CreateUserField(UserFieldTypes.Memory, FieldTypes.DateTime);
        field.FieldType.DateFormat = "dd.MM.yyyy HH:mm:ss";
        field.FieldType.DateTimeRoundtripKind = true;

        field.StringValue = FieldResultFormatter.FormatResult(field, "03.11.2026 12:34:56");

        Assert.AreEqual(new DateTime(2026, 11, 3, 12, 34, 56), field.Value);
    }
}

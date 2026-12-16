using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Provider;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.Calculation;

[Display(Name = "DateTimeRangeDifferenceFlowBlock_DisplayName", Description = "DateTimeRangeDifferenceFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public class DateTimeRangeDifferenceFlowBlock : BaseResultFlowBlock, IValidatableObject
{
    [Display(Name = "DateTimeRangeDifferenceFlowBlock_StartDate", ResourceType = typeof(FlowBloxTexts), Order = 0)]
    public DateTime? StartDate { get; set; }

    [Display(Name = "DateTimeRangeDifferenceFlowBlock_EndDate", ResourceType = typeof(FlowBloxTexts), Order = 1)]
    public DateTime? EndDate { get; set; }

    [Display(Name = "DateTimeRangeDifferenceFlowBlock_PreviousStartDate", ResourceType = typeof(FlowBloxTexts), Order = 2)]
    public DateTime? PreviousStartDate { get; set; }

    [Display(Name = "DateTimeRangeDifferenceFlowBlock_PreviousEndDate", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    public DateTime? PreviousEndDate { get; set; }

    [Required]
    [Display(Name = "DateTimeRangeDifferenceFlowBlock_StartDateField", ResourceType = typeof(FlowBloxTexts), Order = 5)]
    [FlowBloxAssociation]
    public FieldElement StartDateField { get; set; }

    [Required]
    [Display(Name = "DateTimeRangeDifferenceFlowBlock_EndDateField", ResourceType = typeof(FlowBloxTexts), Order = 6)]
    [FlowBloxAssociation]
    public FieldElement EndDateField { get; set; }

    public override List<FieldElement> Fields => new[] { StartDateField, EndDateField }.ExceptNull().ToList();

    public override FlowBlockCategory GetCategory() => FlowBlockCategory.Calculation;

    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.calendar_range, 16, SKColors.DarkGoldenrod);

    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.calendar_range, 32, SKColors.DarkGoldenrod);

    public override void OnAfterCreate()
    {
        var registry = FlowBloxRegistryProvider.GetRegistry();
        StartDateField ??= registry.CreateField(this, fieldType: FieldTypes.DateTime);
        StartDateField.Name = "StartDate";
        StartDateField.FieldType.DateFormat = "yyyy-MM-dd";
        EndDateField ??= registry.CreateField(this, fieldType: FieldTypes.DateTime);
        EndDateField.Name = "EndDate";
        EndDateField.FieldType.DateFormat = "yyyy-MM-dd";
        base.OnAfterCreate();
    }

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.AddRange([nameof(StartDate), nameof(EndDate), nameof(PreviousStartDate), nameof(PreviousEndDate)]);
        return properties;
    }

    public override List<Type> NotificationTypes => [.. base.NotificationTypes, typeof(RangeNotifications)];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!PropertySelectedFieldMap.ContainsKey(nameof(StartDate)) &&
            !PropertySelectedFieldMap.ContainsKey(nameof(EndDate)) &&
            StartDate.HasValue && EndDate.HasValue && StartDate.Value.Date > EndDate.Value.Date)
        {
            yield return new ValidationResult(
                FlowBloxTexts.DateTimeRangeDifferenceFlowBlock_InvalidRange,
                [nameof(StartDate), nameof(EndDate)]);
        }

        if (!PropertySelectedFieldMap.ContainsKey(nameof(PreviousStartDate)) &&
            !PropertySelectedFieldMap.ContainsKey(nameof(PreviousEndDate)) &&
            (PreviousStartDate.HasValue != PreviousEndDate.HasValue ||
                (PreviousStartDate.HasValue && PreviousEndDate.HasValue &&
                    PreviousStartDate.Value.Date > PreviousEndDate.Value.Date)))
        {
            yield return new ValidationResult(
                FlowBloxTexts.DateTimeRangeDifferenceFlowBlock_InvalidRange,
                [nameof(PreviousStartDate), nameof(PreviousEndDate)]);
        }
    }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            try
            {
                var ranges = Subtract(
                    this.Resolve(x => x.StartDate) ?? DateTime.MinValue,
                    this.Resolve(x => x.EndDate) ?? DateTime.MaxValue,
                    this.Resolve(x => x.PreviousStartDate),
                    this.Resolve(x => x.PreviousEndDate));

                GenerateResult(runtime, ranges.Select(range => new Dictionary<FieldElement, string>
                {
                    [StartDateField] = FieldResultFormatter.FormatResult(StartDateField, range.Start),
                    [EndDateField] = FieldResultFormatter.FormatResult(EndDateField, range.End)
                }));
            }
            catch (ArgumentException exception)
            {
                ReportNotificationDetails(runtime, RangeNotifications.InvalidRange, "Invalid date range subtraction inputs.", exception);
                CreateNotification(runtime, RangeNotifications.InvalidRange, report: false);
                GenerateResult(runtime);
            }
        });
    }

    internal static List<DateTimeRange> Subtract(
        DateTime start,
        DateTime end,
        DateTime? previousStart,
        DateTime? previousEnd)
    {
        start = start.Date;
        end = end.Date;
        previousStart = previousStart?.Date;
        previousEnd = previousEnd?.Date;

        if (start > end || previousStart.HasValue != previousEnd.HasValue || previousStart > previousEnd)
            throw new ArgumentException("Ranges must be ordered and previous boundaries must be supplied together.");

        if (!previousStart.HasValue || previousEnd < start || previousStart > end)
            return [new DateTimeRange { Start = start, End = end }];

        var ranges = new List<DateTimeRange>();
        if (start < previousStart)
            ranges.Add(new DateTimeRange { Start = start, End = previousStart.Value.AddDays(-1) });
        if (end > previousEnd)
            ranges.Add(new DateTimeRange { Start = previousEnd.Value.AddDays(1), End = end });
        return ranges;
    }

    public enum RangeNotifications
    {
        [FlowBloxNotification(NotificationType = NotificationType.Error)]
        [Display(Name = "Invalid date range")]
        InvalidRange
    }
}

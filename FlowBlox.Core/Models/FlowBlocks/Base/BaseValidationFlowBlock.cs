using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Logic;
using FlowBlox.Core.Models.Runtime;
using FlowBlox.Core.Util.Fields;
using FlowBlox.Core.Util.Resources;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.Base;

public abstract class BaseValidationFlowBlock : BaseResultFlowBlock
{
    [Display(Name = "ValidationFlowBlock_LogLevel", Description = "ValidationFlowBlock_LogLevel_Tooltip",
        ResourceType = typeof(FlowBloxTexts), Order = 2)]
    [FlowBloxUI(UISelectionButtons.None)]
    [FlowBloxItemsSource(Method = nameof(GetLogLevels))]
    [CustomValidation(typeof(BaseValidationFlowBlock), nameof(ValidateLogLevel))]
    public FlowBloxLogLevel LogLevel { get; set; } = FlowBloxLogLevel.Error;

    [Display(Name = "ValidationFlowBlock_ResultFields", ResourceType = typeof(FlowBloxTexts), Order = 3)]
    [FlowBloxDataGrid]
    public ObservableCollection<ResultFieldByEnumValue<ValidationDestinations>> ResultFields { get; set; } = [];

    public override List<FieldElement> Fields => ResultFields
        .Where(mapping => mapping.EnumValue.HasValue)
        .Select(mapping => mapping.ResultField)
        .ExceptNull()
        .ToList();

    public override SKImage Icon16 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.clipboard_check_outline, 16, SKColors.Teal);
    public override SKImage Icon32 => FlowBloxIconUtil.CreateFromSVG(FlowBloxIcons.clipboard_check_outline, 32, SKColors.Teal);

    public override FlowBlockCategory GetCategory() => FlowBlockCategory.Logic;
    public override FlowBlockCardinalities GetInputCardinality() => FlowBlockCardinalities.Many;

    public IEnumerable<FlowBloxLogLevel> GetLogLevels() => [FlowBloxLogLevel.Info, FlowBloxLogLevel.Warning, FlowBloxLogLevel.Error];

    public static ValidationResult ValidateLogLevel(FlowBloxLogLevel value, ValidationContext context)
    {
        return value is FlowBloxLogLevel.Info or FlowBloxLogLevel.Warning or FlowBloxLogLevel.Error
            ? ValidationResult.Success
            : new ValidationResult(
                FlowBloxResourceUtil.GetLocalizedString("ValidationFlowBlock_InvalidLogLevel"),
                [context.MemberName]);
    }

    public override void OnAfterCreate()
    {
        CreateDestinationResultField(ResultFields, ValidationDestinations.Success, FieldTypes.Boolean);
        CreateDestinationResultField(ResultFields, ValidationDestinations.LogLevel);
        CreateDestinationResultField(ResultFields, ValidationDestinations.LogMessage);
        base.OnAfterCreate();
    }

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(LogLevel));
        return properties;
    }

    public override bool Execute(BaseRuntime runtime, object data)
    {
        return Invoke(runtime, data, () =>
        {
            var message = GetValidationFailureMessage();
            var valid = message == null;
            message ??= string.Empty;
            var configuredLevel = this.Resolve(block => block.LogLevel);
            var notification = configuredLevel is FlowBloxLogLevel.Warning or FlowBloxLogLevel.Error
                ? GetValidationNotification(configuredLevel)
                : null;
            FlowBloxLogLevel? logLevel = configuredLevel;
            if (notification != null)
            {
                logLevel = GetCurrentNotificationType(notification) switch
                {
                    NotificationType.None => null,
                    NotificationType.Warning => FlowBloxLogLevel.Warning,
                    _ => FlowBloxLogLevel.Error
                };
            }
            var row = new ResultFieldByEnumValueResultBuilder<ValidationDestinations>()
                .For(ValidationDestinations.Success, valid || logLevel != FlowBloxLogLevel.Error ? "true" : "false")
                .For(ValidationDestinations.LogLevel, valid ? string.Empty : logLevel?.ToString() ?? "None")
                .For(ValidationDestinations.LogMessage, message)
                .Build(ResultFields);
            GenerateResult(runtime, [row]);

            if (!valid)
            {
                if (notification != null)
                {
                    ReportNotificationDetails(runtime, notification, message);
                    CreateNotification(runtime, notification, report: false);
                }
                else if (logLevel.HasValue)
                {
                    runtime.Report(message, logLevel.Value);
                }
            }
        });
    }

    protected abstract string? GetValidationFailureMessage();

    protected abstract Enum GetValidationNotification(FlowBloxLogLevel logLevel);
}

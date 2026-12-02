using System.ComponentModel.DataAnnotations;
using System.Xml;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Extensions;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Models.Runtime;
using SkiaSharp;

namespace FlowBlox.Core.Models.FlowBlocks.Images;

[CustomValidation(typeof(ImagePipeFlowBlock), nameof(ValidateImageFields))]
public abstract class ImagePipeFlowBlock : BasePipeFlowBlock
{
    [Display(Name = "ImagePipeFlowBlock_OutputFormat", Description = "ImagePipeFlowBlock_OutputFormat_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 20)]
    [EnumDataType(typeof(ImageOutputFormat))]
    public ImageOutputFormat OutputFormat { get; set; } = ImageOutputFormat.Png;

    [Display(Name = "ImagePipeFlowBlock_Quality", Description = "ImagePipeFlowBlock_Quality_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 21)]
    [Range(0, 100)]
    public int Quality { get; set; } = 90;

    [Display(Name = "ImagePipeFlowBlock_BackgroundColor", Description = "ImagePipeFlowBlock_BackgroundColor_Tooltip", ResourceType = typeof(FlowBloxTexts), Order = 22)]
    [Required]
    [RegularExpression(@"#[0-9a-fA-F]{6}")]
    public string BackgroundColor { get; set; } = "#FFFFFF";

    public override FieldTypes DefaultResultFieldType => FieldTypes.ByteArray;

    protected abstract Enum FailureNotification { get; }

    public override FlowBlockCategory GetCategory() => FlowBlockCategory.Images;

    public override List<FieldElement> GetPossibleInputFields() => base.GetPossibleInputFields()
        .Where(field => field.FieldType?.FieldType == FieldTypes.ByteArray)
        .ToList();

    public override List<Type> NotificationTypes
    {
        get
        {
            var types = base.NotificationTypes;
            types.Add(FailureNotification.GetType());
            return types;
        }
    }

    public override List<string> GetDisplayableProperties()
    {
        var properties = base.GetDisplayableProperties();
        properties.Add(nameof(OutputFormat));
        return properties;
    }

    public static ValidationResult? ValidateImageFields(ImagePipeFlowBlock block, ValidationContext context)
    {
        if (block.InputField != null && block.InputField.FieldType?.FieldType != FieldTypes.ByteArray)
            return new ValidationResult(FlowBloxTexts.ImagePipeFlowBlock_ByteArrayRequired, [nameof(InputField)]);

        if (block.ResultField != null && block.ResultField.FieldType?.FieldType != FieldTypes.ByteArray)
            return new ValidationResult(FlowBloxTexts.ImagePipeFlowBlock_ByteArrayRequired, [nameof(ResultField)]);

        return ValidationResult.Success;
    }

    public override bool Execute(BaseRuntime runtime, object data) => Invoke(runtime, data, () =>
    {
        byte[] output;
        try
        {
            var bytes = InputField?.Value as byte[];
            if (bytes == null || bytes.Length == 0)
                throw new InvalidDataException("The image input field must contain a non-empty byte array.");

            using var image = ProcessImage(bytes);
            output = ImageProcessing.Encode(
                image,
                this.Resolve(owner => owner.OutputFormat),
                this.Resolve(owner => owner.Quality),
                this.Resolve(owner => owner.BackgroundColor));
        }
        catch (Exception exception) when (exception is InvalidDataException or XmlException
            or ArgumentException or NotSupportedException or OverflowException)
        {
            CreateNotification(runtime, FailureNotification, exception);
            GenerateResult(runtime);
            return;
        }

        GenerateResult(runtime, Convert.ToBase64String(output));
    });

    protected abstract SKImage ProcessImage(byte[] bytes);
}

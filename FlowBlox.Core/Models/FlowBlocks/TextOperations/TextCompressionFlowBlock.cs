using System.ComponentModel.DataAnnotations;

namespace FlowBlox.Core.Models.FlowBlocks.TextOperations;

[Display(Name = "TextCompressionFlowBlock_DisplayName", Description = "TextCompressionFlowBlock_Description", ResourceType = typeof(FlowBloxTexts))]
public sealed class TextCompressionFlowBlock : TextCompressionPipeFlowBlockBase
{
    protected override TextCompressionNotifications FailureNotification => TextCompressionNotifications.CompressionFailed;

    protected override string Transform(string text, CancellationToken cancellationToken)
    {
        return Strategy.Compress(text, cancellationToken);
    }
}

using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Util.Knowledge.Embeddings;

namespace FlowBlox.Core.Models.Components.Knowledge.Embeddings;

[Display(Name = "TextEmbeddingProvider_DisplayName", ResourceType = typeof(FlowBloxTexts))]
[PluralDisplayName(nameof(FlowBloxTexts.TextEmbeddingProvider_DisplayName), typeof(FlowBloxTexts))]
public abstract class TextEmbeddingProviderBase : ManagedObject
{
    public abstract string GetProfile();

    public abstract Task<IReadOnlyList<float[]>> EmbedAsync(
        IReadOnlyList<string> texts,
        CancellationToken cancellationToken);

    public virtual IReadOnlyList<string> SplitText(string content, int size, int overlap) =>
        KnowledgeTextChunks.Split(content, size, overlap);
}

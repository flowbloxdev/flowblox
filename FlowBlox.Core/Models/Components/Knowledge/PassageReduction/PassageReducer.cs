using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;
using FlowBlox.Core.Models.Runtime;

namespace FlowBlox.Core.Models.Components.Knowledge.PassageReduction;

[PluralDisplayName(nameof(FlowBloxTexts.PassageReducer_DisplayName_Plural), typeof(FlowBloxTexts))]
public abstract class PassageReducer : ManagedObject
{
    internal virtual bool AllowsOverlappingScores => false;

    /// <summary>
    /// Reduces the context using the supplied selection configuration and the current runtime.
    /// </summary>
    public abstract string Reduce(ContextSelectionConfiguration configuration, BaseRuntime runtime);
}

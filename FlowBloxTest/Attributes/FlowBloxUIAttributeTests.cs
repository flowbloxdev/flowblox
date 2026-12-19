using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.TextOperations;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider;

namespace FlowBloxTest.Attributes;

[TestClass]
[TestCategory(FlowBloxTestCategories.UnitTest)]
public sealed class FlowBloxUIAttributeTests
{
    [TestMethod]
    public void UiValidation_AcceptsTemplatesWithReferencesResolvedAtRuntime()
    {
        var project = new FlowBloxProject();
        using var scope = FlowBloxRegistryProvider.BeginScopedRegistry(project.FlowBloxRegistry);
        var block = new FormatFlowBlock { Name = "Format" };
        var field = new FieldElement(block) { Name = "Value" };
        block.Fields.Add(field);
        block.OnAfterLoad();
        project.FlowBloxRegistry.Register(field);
        Assert.IsTrue(project.FlowBloxRegistry.HasField(field.FullyQualifiedName));

        // The unresolved field can produce a runtime warning. Editing the expression must still succeed.
        var expression = $"{field.FullyQualifiedName} $GenerationStrategy::TestExpectations $MissingBlock::Value";
        var context = new ValidationContext(block) { MemberName = nameof(FormatFlowBlock.FormatExpression) };

        Assert.AreEqual(ValidationResult.Success, new FlowBloxUIAttribute().GetValidationResult(expression, context));
    }
}

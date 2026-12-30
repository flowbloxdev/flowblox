using FlowBlox.Core.Provider.Placeholders;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.Project;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Retains the original atomic placeholder insertion and caret behavior for both frameworks.
/// </summary>
public static class PropertyTextInsertion
{
        public static void ApplyGenerationStrategyDataElementsToTextBox(IEnumerable<FlowBloxGenerationStrategyPlaceholderElement> generationStrategyDataElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            var defs = (generationStrategyDataElements ?? Enumerable.Empty<FlowBloxGenerationStrategyPlaceholderElement>())
                .Select(x => x?.Placeholder)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!);

            ApplyFieldDefinitionsToTextBox(defs, textBox);
        }

        public static void ApplyInputFileElementsToTextBox(IEnumerable<FlowBloxInputFilePlaceholderElement> inputFileElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            var defs = (inputFileElements ?? Enumerable.Empty<FlowBloxInputFilePlaceholderElement>())
                .Select(x => x?.Placeholder)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x!);

            ApplyFieldDefinitionsToTextBox(defs, textBox);
        }

        public static void ApplyOptionElementsToTextBox(IEnumerable<OptionElement> optionElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            var defs = (optionElements ?? Enumerable.Empty<OptionElement>())
                .Select(o => o.Name)
                .Select(name => FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Options, name));

            ApplyFieldDefinitionsToTextBox(defs, textBox);
        }

        public static void ApplyProjectPropertyElementsToTextBox(IEnumerable<FlowBloxProjectPropertyElement> projectPropertyElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            var defs = (projectPropertyElements ?? Enumerable.Empty<FlowBloxProjectPropertyElement>())
                .Select(p => p?.Key)
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Select(key => FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.Project, key));

            ApplyFieldDefinitionsToTextBox(defs, textBox);
        }

        public static void ApplyFieldElementsToTextBox(IEnumerable<FieldElement> fieldElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            var defs = fieldElements.Select(f => f.FullyQualifiedName);
            ApplyFieldDefinitionsToTextBox(defs, textBox);
        }

        public static void ApplyFieldDefinitionsToTextBox(IEnumerable<string> fieldDefinitions, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            foreach (var fieldDefinition in fieldDefinitions)
            {
                var selectionStart = textBox.SelectionStart;
                var selectionLength = textBox.SelectionLength;

                textBox.Text = textBox.Text.Remove(selectionStart, selectionLength).Insert(selectionStart, fieldDefinition);

                // Set caret to the end of inserted text
                textBox.SelectionStart = selectionStart + fieldDefinition.Length;
                textBox.SelectionLength = 0;
            }
        }

}

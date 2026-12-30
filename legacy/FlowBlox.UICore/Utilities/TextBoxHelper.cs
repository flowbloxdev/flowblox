using FlowBlox.Core.Provider.Placeholders;
using System.Text.RegularExpressions;
using System.Windows;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Util.FlowBlocks;
using FlowBlox.UICore.Views;
using FlowBlox.UICore.PropertyView.Resolver;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Models.DialogService;
using FlowBlox.UICore.Enums;
using FlowBlox.Core.Utilities;
using FlowBlox.Core.Models.Project;
using FlowBlox.Core.Provider.Placeholders.GenerationStrategy;
using FlowBlox.UICore.Models.FieldSelection;


namespace FlowBlox.UICore.Utilities
{
    public static class TextBoxHelper
    {
        public static FieldSelectionWindowArgs CreateFieldSelectionWindowArgs(object target, FlowBloxFieldSelectionAttribute fieldSelection, object parent = null) =>
            FieldSelectionArguments.CreateFieldSelectionWindowArgs(target, fieldSelection, parent);

        public static FieldSelectionWindowResult ShowFieldSelectionDialog(
            FieldSelectionWindowArgs args,
            Window ownerWindow)
        {
            var win = new FieldSelectionWindow(args)
            {
                Owner = ownerWindow,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };

            if (win.ShowDialog() != true || win.Result == null)
                return null;

            return win.Result;
        }

        public static void ShowFieldSelectionDialog(
            object target,
            FlowBloxUIAttribute uiAttribute,
            FlowBloxFieldSelectionAttribute fieldSelection,
            FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox,
            Window ownerWindow)
        {
            var args = CreateFieldSelectionWindowArgs(target, fieldSelection);
            ShowFieldSelectionDialog(target, args, textBox, ownerWindow);
        }

        public static void ShowFieldSelectionDialog(
            object target,
            FlowBloxUIAttribute uiAttribute,
            FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox,
            Window ownerWindow)
        {
            ShowFieldSelectionDialog(target, uiAttribute, fieldSelection: null, textBox, ownerWindow);
        }

        public static void ShowFieldSelectionDialog(
            object target,
            FieldSelectionWindowArgs args,
            FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox,
            Window ownerWindow)
        {
            var result = ShowFieldSelectionDialog(args, ownerWindow);
            if (result == null)
                return;

            if (result.SelectionMode == FieldSelectionMode.Fields)
            {
                FlowBlockHelper.ApplyFieldSelectionRequiredOption(target, result.SelectedFields, result.IsRequired);
                ApplyFieldElementsToTextBox(result.SelectedFields, textBox);
            }
            else if (result.SelectionMode == FieldSelectionMode.ProjectProperties)
            {
                ApplyProjectPropertyElementsToTextBox(result.SelectedProjectProperties, textBox);
            }
            else
            {
                if (result.SelectionMode == FieldSelectionMode.Vault)
                    ApplyFieldDefinitionsToTextBox(result.SelectedVaultReferences, textBox);
                else if (result.SelectionMode == FieldSelectionMode.Options)
                    ApplyOptionElementsToTextBox(result.SelectedOptions, textBox);
                else if (result.SelectionMode == FieldSelectionMode.InputFiles)
                    ApplyInputFileElementsToTextBox(result.SelectedInputFiles, textBox);
                else
                    ApplyGenerationStrategyDataElementsToTextBox(result.SelectedGenerationStrategyData, textBox);
            }
        }

        public static void ApplyGenerationStrategyDataElementsToTextBox(IEnumerable<FlowBloxGenerationStrategyPlaceholderElement> generationStrategyDataElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
            => Shared.Utilities.PropertyTextInsertion.ApplyGenerationStrategyDataElementsToTextBox(generationStrategyDataElements, textBox);

        public static void ApplyInputFileElementsToTextBox(IEnumerable<FlowBloxInputFilePlaceholderElement> inputFileElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
            => Shared.Utilities.PropertyTextInsertion.ApplyInputFileElementsToTextBox(inputFileElements, textBox);

        public static void ApplyOptionElementsToTextBox(IEnumerable<OptionElement> optionElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
            => Shared.Utilities.PropertyTextInsertion.ApplyOptionElementsToTextBox(optionElements, textBox);

        public static void ApplyProjectPropertyElementsToTextBox(IEnumerable<FlowBloxProjectPropertyElement> projectPropertyElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
            => Shared.Utilities.PropertyTextInsertion.ApplyProjectPropertyElementsToTextBox(projectPropertyElements, textBox);

        public static void ApplyFieldElementsToTextBox(IEnumerable<FieldElement> fieldElements, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
            => Shared.Utilities.PropertyTextInsertion.ApplyFieldElementsToTextBox(fieldElements, textBox);

        public static void ApplyFieldDefinitionsToTextBox(IEnumerable<string> fieldDefinitions, FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
            => Shared.Utilities.PropertyTextInsertion.ApplyFieldDefinitionsToTextBox(fieldDefinitions, textBox);

        /// <summary>
        /// Opens the toolbox dialog to select a snippet and inserts it into the TextBox.
        /// </summary>
        public static void ShowToolboxDialog(FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox, string? toolboxCategory, Window owner)
        {
            var dialog = new ToolboxWindow(true, toolboxCategory)
            {
                Owner = owner,
                WindowStartupLocation = WindowStartupLocation.CenterOwner
            };
            if (dialog.ShowDialog() == true)
            {
                textBox.Text = dialog.SelectedToolboxElement.Content;
            }
        }

        /// <summary>
        /// Opens the toolbox dialog for editing a regular expression inside a selected parameter (%%param%%).
        /// </summary>
        public static void ShowEditValueDialogForRegex(FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox, string parameterLabel, Window window)
        {
            var parameter = GetSelectedParameterMatch(textBox);
            if (parameter != null)
            {
                var dialogService = FlowBloxServiceLocator.Instance.GetService<IDialogService>();
                var editValueResult = dialogService.InvokeEditValue(new EditValueRequest()
                {
                    IsRegex = true,
                    IsMultiline = false,
                    ParameterName = parameter.Value,
                    EditMode = EditMode.Developer
                }, window);

                if (editValueResult.Success)
                {
                    string regexValue = editValueResult.IsMaskedRegexString
                        ? RegexUtil.EscapeRegexValue(editValueResult.Value)
                        : editValueResult.Value;

                    string updatedText = textBox.Text.Remove(parameter.Index, parameter.Length);
                    updatedText = updatedText.Insert(parameter.Index, regexValue);
                    textBox.Text = updatedText;
                    textBox.SelectionStart = parameter.Index + regexValue.Length;
                    textBox.SelectionLength = 0;
                }
            }
        }

        /// <summary>
        /// Registers a click handler on the TextBox to detect and edit regex placeholders (%%parameter%%).
        /// </summary>
        public static void RegisterRegexOnParameterSelectedAction(ITextBoxLike textBox, Window window)
        {
            textBox.AddClickHandler((sender, args) =>
            {
                string parameterName = GetSelectedParameter(textBox);
                if (!string.IsNullOrEmpty(parameterName))
                {
                    ShowEditValueDialogForRegex(textBox, parameterName, window);
                    args.Handled = true;
                }
            });
        }

        /// <summary>
        /// Registers a click handler for field selection insertion when a parameter is selected.
        /// </summary>
        public static void RegisterOnParameterSelectedAction(object target, ITextBoxLike textBox, Window window)
        {
            textBox.AddClickHandler((sender, args) =>
            {
                string parameterName = GetSelectedParameter(textBox);
                if (!string.IsNullOrEmpty(parameterName))
                {
                    var dialogService = FlowBloxServiceLocator.Instance.GetService<IDialogService>();
                    var insertTextOrFieldResult = dialogService.InvokeInsertTextOrField(target as BaseFlowBlock, parameterName, window);

                    if (insertTextOrFieldResult.Success)
                    {
                        string insertedValue = insertTextOrFieldResult.InsertedValue;
                        var parameterNameIndex = textBox.Text.IndexOf(parameterName);
                        textBox.Text = textBox.Text.Replace(parameterName, insertedValue);
                        if (!string.IsNullOrEmpty(insertedValue))
                            textBox.SelectionStart = parameterNameIndex + insertedValue.Length;
                        else
                            textBox.SelectionStart = parameterNameIndex;

                        if (insertTextOrFieldResult.SelectedField != null)
                        {
                            FlowBlockHelper.ApplyFieldSelectionRequiredOption(target, [insertTextOrFieldResult.SelectedField], insertTextOrFieldResult.IsSelectedFieldRequired);
                        }
                    }
                    args.Handled = true;
                }
            });
        }

        /// <summary>
        /// Extracts the selected %%parameter%% placeholder in the TextBox, if any.
        /// </summary>
        public static string GetSelectedParameter(FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            return GetSelectedParameterMatch(textBox)?.Value ?? string.Empty;
        }

        private static Match GetSelectedParameterMatch(FlowBlox.UICore.Shared.Interfaces.IPropertyTextEditor textBox)
        {
            var regex = new Regex("%%.*?%%");
            var matches = regex.Matches(textBox.Text);

            foreach (Match match in matches)
            {
                if (textBox.SelectionStart >= match.Index &&
                    textBox.SelectionStart <= match.Index + match.Length)
                {
                    return match;
                }
            }

            return null;
        }
    }
}

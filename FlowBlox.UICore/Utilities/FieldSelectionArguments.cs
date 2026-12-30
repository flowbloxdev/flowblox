using FlowBlox.Core.Attributes;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Models.FlowBlocks.Base;
using FlowBlox.Core.Provider.Placeholders.GenerationStrategy;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Models.FieldSelection;
using FlowBlox.UICore.PropertyView.Resolver;

namespace FlowBlox.UICore.Utilities
{
    public static class FieldSelectionArguments
    {
        public static FieldSelectionWindowArgs CreateFieldSelectionWindowArgs(
            object target,
            FlowBloxFieldSelectionAttribute fieldSelection,
            object parent = null)
        {
            var args = new FieldSelectionWindowArgs
            {
                FlowBlock = target as BaseFlowBlock ?? parent as BaseFlowBlock,
                SelectionMode = FieldSelectionMode.Fields
            };

            if (fieldSelection != null)
            {
                args.IsRequired = fieldSelection.DefaultRequiredValue;
                args.HideRequired = fieldSelection.HideRequiredCheckbox;

                var modes = fieldSelection.AllowedFieldSelectionModes;
                if (!string.IsNullOrWhiteSpace(fieldSelection.AllowedFieldSelectionModesMethod))
                {
                    var resolution = SelectionMethodResolver.ResolveSelectionFilterMethodFromTargetOrParent(
                        target, null, fieldSelection.AllowedFieldSelectionModesMethod);
                    
                    if (resolution?.Method == null || 
                        resolution.Method.GetParameters().Length != 0 || 
                        resolution.Method.Invoke(resolution.InvocationTarget, null) is not FieldSelectionModes dynamicModes)
                    {
                        throw new InvalidOperationException($"Field selection method '{fieldSelection.AllowedFieldSelectionModesMethod}' must be parameterless and return FieldSelectionModes.");
                    }
                        
                    modes = dynamicModes;
                }

                var allowedModes = ConvertAllowedModes(modes);
                if (allowedModes != null)
                    args.AllowedFieldSelectionModes = allowedModes;
            }

            if (args.AllowedFieldSelectionModes != null &&
                args.AllowedFieldSelectionModes.Contains(FieldSelectionMode.GenerationStrategyData))
            {
                args.GenerationStrategyDataElements = FlowBloxGenerationStrategyPlaceholderProvider.GetElements();
            }
            return args;
        }

        private static FieldSelectionMode[] ConvertAllowedModes(FieldSelectionModes allowedModes)
        {
            if (allowedModes == FieldSelectionModes.Default)
                return null;

            var list = new List<FieldSelectionMode>();
            if (allowedModes.HasFlag(FieldSelectionModes.Fields))
                list.Add(FieldSelectionMode.Fields);
            if (allowedModes.HasFlag(FieldSelectionModes.ProjectProperties))
                list.Add(FieldSelectionMode.ProjectProperties);
            if (allowedModes.HasFlag(FieldSelectionModes.Options))
                list.Add(FieldSelectionMode.Options);
            if (allowedModes.HasFlag(FieldSelectionModes.InputFiles))
                list.Add(FieldSelectionMode.InputFiles);
            if (allowedModes.HasFlag(FieldSelectionModes.GenerationStrategyData))
                list.Add(FieldSelectionMode.GenerationStrategyData);

            if (allowedModes.HasFlag(FieldSelectionModes.Vault))
                list.Add(FieldSelectionMode.Vault);

            return list.ToArray();
        }

    }
}

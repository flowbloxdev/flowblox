using FlowBlox.Core.Models.Project;

namespace FlowBlox.Core.Provider.Placeholders.InputFile
{
    public static class FlowBloxInputFilePlaceholderProvider
    {
        public static IReadOnlyList<FlowBloxInputFilePlaceholderElement> GetElements(
            string projectInputDirectory,
            FlowBloxInputFile inputFile = null)
        {
            var relativePath = FlowBloxInputFileHelper.NormalizeRelativePath(inputFile?.RelativePath ?? string.Empty);
            var absolutePath = string.Empty;

            if (!string.IsNullOrWhiteSpace(relativePath) && !string.IsNullOrWhiteSpace(projectInputDirectory))
            {
                try
                {
                    absolutePath = FlowBloxInputFileHelper.BuildAbsoluteTargetPath(projectInputDirectory, relativePath);
                }
                catch
                {
                    absolutePath = string.Empty;
                }
            }

            var elements = new List<FlowBloxInputFilePlaceholderElement>
            {
                new FlowBloxInputFilePlaceholderElement
                {
                    Key = "Path",
                    DisplayName = "Input file path",
                    Description = "Absolute path to the current managed input file.",
                    Value = absolutePath
                },
                new FlowBloxInputFilePlaceholderElement
                {
                    Key = "RelativePath",
                    DisplayName = "Input file relative path",
                    Description = "Relative path of the current managed input file inside the project input directory.",
                    Value = relativePath
                }
            };
            if (inputFile?.IsDistributedScript == true)
                elements.Add(new FlowBloxInputFilePlaceholderElement
                {
                    Key = "GenAIModelFolder",
                    DisplayName = FlowBloxTexts.FlowBloxInputFile_GenAIModelFolder,
                    Description = FlowBloxTexts.FlowBloxInputFile_GenAIModelFolder_Tooltip,
                    Value = string.Empty
                });
            return elements;
        }
    }
}


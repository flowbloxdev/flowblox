using FlowBlox.Core.Provider.Placeholders;
using FlowBlox.Core.Enums;
using FlowBlox.Core.Util.LocalAI;
using System;
using System.IO;
using System.Linq;
using System.Text;
using FlowBlox.Core.Util;
using FlowBlox.Core.Exceptions;
using FlowBlox.Core.Logging;

namespace FlowBlox.Core.Models.Project
{
    public static class FlowBloxInputFileHelper
    {
        public static string NormalizeRelativePath(string relativePath)
        {
            if (relativePath == null)
                return string.Empty;

            return relativePath.Replace('\\', '/').Trim('/');
        }

        /// <summary>
        /// Validates that the given relative path stays inside the project input directory.
        /// Prevents rooted paths and path traversal ("..").
        /// </summary>
        public static void ValidateRelativePathOrThrow(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath))
                throw new InvalidOperationException("RelativePath is empty.");

            if (Path.IsPathRooted(relativePath))
                throw new InvalidOperationException("RelativePath must not be rooted.");

            var normalized = NormalizeRelativePath(relativePath);
            if (normalized.Length == 0)
                throw new InvalidOperationException("RelativePath is invalid.");

            var segments = normalized.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            if (segments.Any(s => s == "." || s == ".."))
                throw new InvalidOperationException("RelativePath must not contain '.' or '..' segments.");
        }

        public static string BuildAbsoluteTargetPath(string projectInputDirectory, string relativePath)
        {
            ValidateRelativePathOrThrow(relativePath);

            if (string.IsNullOrWhiteSpace(projectInputDirectory))
                throw new InvalidOperationException("Project input directory is not configured.");

            var normalizedRelativePath = NormalizeRelativePath(relativePath);
            var combined = Path.Combine(projectInputDirectory, normalizedRelativePath);

            // Ensure the result is still under projectInputDirectory.
            var fullBase = IOUtil.EnsureTrailingDirectorySeparator(IOUtil.NormalizePath(projectInputDirectory, trimTrailingDirectorySeparator: true));
            var fullTarget = IOUtil.NormalizePath(combined);

            if (!fullTarget.StartsWith(fullBase, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("RelativePath escapes the project input directory.");

            return fullTarget;
        }

        public static string ReplaceInputFilePlaceholders(string input, FlowBloxProject project, FlowBloxInputFile template)
        {
            if (input == null)
                return null;

            if (project == null || template == null)
                return input;

            var absolutePath = string.Empty;
            var relativePath = NormalizeRelativePath(template.RelativePath ?? string.Empty);

            if (!string.IsNullOrWhiteSpace(relativePath) && !string.IsNullOrWhiteSpace(project.ProjectInputDirectory))
            {
                try
                {
                    absolutePath = BuildAbsoluteTargetPath(project.ProjectInputDirectory, relativePath);
                }
                catch
                {
                    absolutePath = string.Empty;
                }
            }

            var replaced = input;
            // Canonical FlowBlox placeholder syntax.
            replaced = ReplaceOrdinalIgnoreCase(replaced, FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.InputFile, "Path"), absolutePath);
            replaced = ReplaceOrdinalIgnoreCase(replaced, FlowBloxSourceIds.GetPlaceholder(FlowBloxSourceId.InputFile, "RelativePath"), relativePath);
            const string modelFolder = "$InputFile::GenAIModelFolder";
            if (replaced.Contains(modelFolder, StringComparison.OrdinalIgnoreCase))
            {
                var script = template.ResolveScriptName(project);
                var model = LocalAIScriptCatalog.RequireGenAI(script);
                replaced = ReplaceOrdinalIgnoreCase(replaced, modelFolder, model.ModelFolder);
            }
            return replaced;
        }

        private static string ReplaceOrdinalIgnoreCase(string input, string search, string replacement)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(search))
                return input;

            var source = input;
            var index = source.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            if (index < 0)
                return source;

            var builder = new StringBuilder(source.Length + Math.Max(0, replacement?.Length ?? 0));
            var currentIndex = 0;
            var replacementSafe = replacement ?? string.Empty;

            while (index >= 0)
            {
                builder.Append(source, currentIndex, index - currentIndex);
                builder.Append(replacementSafe);
                currentIndex = index + search.Length;
                index = source.IndexOf(search, currentIndex, StringComparison.OrdinalIgnoreCase);
            }

            builder.Append(source, currentIndex, source.Length - currentIndex);
            return builder.ToString();
        }

        /// <summary>
        /// Creates the input directory and materializes managed files according to each file's sync mode.
        /// Returns the prepared directory, or an empty string when no input directory is configured.
        /// </summary>
        public static string PrepareInputDirectory(FlowBloxProject project, string inputDirectory = null, bool deferScriptFields = false)
        {
            var directory = inputDirectory ?? project?.ProjectInputDirectory;
            if (string.IsNullOrWhiteSpace(directory))
                return string.Empty;

            SynchronizeInputFiles(project, directory, deferScriptFields);
            return directory;
        }

        /// <summary>
        /// Synchronizes all managed input files into the project input directory according to each file SyncMode.
        /// </summary>
        private static void SynchronizeInputFiles(FlowBloxProject project, string inputDirectory, bool deferScriptFields)
        {
            try
            {
                Directory.CreateDirectory(inputDirectory);
            }
            catch (Exception exception)
            {
                throw MaterializationFailure(inputDirectory, null, exception);
            }

            if (project == null)
                return;

            if (project.InputFiles == null || project.InputFiles.Count == 0)
                return;

            foreach (var tpl in project.InputFiles)
            {
                // Runner input overrides are applied after the project has been loaded.
                if (deferScriptFields && tpl.HasScriptField)
                    continue;
                EnsureInputFileExists(project, tpl, inputDirectory);
            }
        }

        /// <summary>
        /// Materializes one managed input file according to its sync mode.
        /// </summary>
        public static void EnsureInputFileExists(FlowBloxProject project, FlowBloxInputFile inputFile, string inputDirectory = null)
        {
            if (project == null || inputFile == null || string.IsNullOrWhiteSpace(inputFile.RelativePath))
                return;

            var inputDir = inputDirectory;
            try
            {
                if (inputFile.IsInherited || inputFile.HasScriptField)
                    inputFile.OwnerProject = project;
                inputDir ??= project.ProjectInputDirectory;
                if (string.IsNullOrWhiteSpace(inputDir))
                    return;

                Directory.CreateDirectory(inputDir);

                var targetPath = BuildAbsoluteTargetPath(inputDir, inputFile.RelativePath);
                if (File.Exists(targetPath) && inputFile.SyncMode != FlowBloxInputFileSyncMode.AlwaysOverwrite)
                    return;

                var parentDir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrWhiteSpace(parentDir))
                    Directory.CreateDirectory(parentDir);

                File.WriteAllBytes(targetPath, inputFile.ContentBytes ?? Array.Empty<byte>());
            }
            catch (Exception exception)
            {
                throw MaterializationFailure(inputDir, inputFile.RelativePath, exception);
            }
        }

        private static InputFileMaterializationException MaterializationFailure(string directory, string relativePath, Exception exception)
        {
            var failure = new InputFileMaterializationException(directory, relativePath, exception);
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to materialize project input files.", failure);
            return failure;
        }
    }
}

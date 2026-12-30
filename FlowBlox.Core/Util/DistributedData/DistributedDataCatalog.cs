using FlowBlox.Core.Constants;

namespace FlowBlox.Core.Util.DistributedData
{
    public static class DistributedDataCatalog
    {
        public const string PythonType = "python";
        public const string SkillProjectType = "skill_project";
        public const string DemoPromptType = "demo_prompts";
        public const string ExampleProjectType = "example_project";
        public const string UtilityProjectType = "utility_project";

        internal static string DefaultDataDirectory => GetApplicationDataDirectories()
            .FirstOrDefault(directory => Directory.Exists(Path.Combine(directory, SkillProjectType))) ??
            Path.Combine(GlobalPaths.CurrentDirectory, "data");

        private static readonly IReadOnlyDictionary<string, string> FormerPythonScriptNames =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["download_qwen3_instruct_onnx.py"] = "download_qwen3_4b_instruct_2507_onnx.py",
                ["download_phi4_onnx.py"] = "download_phi4_14b_onnx.py",
                ["download_bge_reranker_model.py"] = "download_bge_reranker_v2_m3_onnx.py",
                ["download_context_selection_model.py"] = "download_mmarco_minilmv2_onnx.py",
                ["download_embedding_model.py"] = "download_paraphrase_multilingual_minilm_l12_v2_onnx.py",
                ["download_text_classification_model.py"] = "download_multilingual_minilmv2_l6_nli_onnx.py",
                ["export_onnx_qa_model.py"] = "export_mdeberta_v3_base_squad2_onnx.py"
            };

        private static readonly IReadOnlyDictionary<string, string> SupportedTypes =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [PythonType] = ".py",
                [SkillProjectType] = ".fbprj",
                [DemoPromptType] = ".txt",
                [ExampleProjectType] = ".fbprj",
                [UtilityProjectType] = ".fbprj"
            };

        public static IReadOnlyList<DistributedDataType> GetDataTypes() =>
            SupportedTypes
                .Select(x => new DistributedDataType(x.Key, FindFiles(x.Key, x.Value)))
                .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

        public static IReadOnlyList<string> GetPythonScriptNames() => FindFiles(PythonType, SupportedTypes[PythonType]);

        internal static string CanonicalPythonScriptName(string fileName) =>
            fileName != null && FormerPythonScriptNames.TryGetValue(fileName, out var currentName) ? currentName : fileName;

        internal static string RequirePythonScript(string fileName) =>
            ResolvePath(PythonType, fileName) ??
            throw new FileNotFoundException($"Distributed Python script '{fileName}' was not found.", fileName);

        public static string ReadContent(string dataType, string fileName)
        {
            var path = ResolvePath(dataType, fileName);
            if (path == null)
                throw new InvalidOperationException($"Distributed data file '{fileName}' was not found in type '{dataType}'.");

            return File.ReadAllText(path);
        }

        public static string? ResolvePath(string dataType, string fileName)
        {
            ValidateRequest(dataType, fileName);
            var type = SupportedTypes.FirstOrDefault(x =>
                string.Equals(x.Key, dataType, StringComparison.OrdinalIgnoreCase));
            if (string.IsNullOrWhiteSpace(type.Key))
                return null;
            if (!string.Equals(Path.GetExtension(fileName), type.Value, StringComparison.OrdinalIgnoreCase))
                return null;

            if (string.Equals(type.Key, PythonType, StringComparison.OrdinalIgnoreCase))
                fileName = CanonicalPythonScriptName(fileName);
            return GetTypeDirectories(type.Key)
                .Select(directory => Path.Combine(directory, fileName))
                .FirstOrDefault(File.Exists);
        }

        public static bool IsSupportedType(string dataType) =>
            SupportedTypes.ContainsKey(dataType ?? string.Empty);

        public static bool IsDistributedDataPath(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
                return false;

            var fullPath = Path.GetFullPath(path);
            return GetDataDirectories().Concat(GetTypeDirectories(SkillProjectType)).Any(directory =>
            {
                var directoryPath = Path.GetFullPath(directory)
                    .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                    Path.DirectorySeparatorChar;
                return fullPath.StartsWith(directoryPath, StringComparison.OrdinalIgnoreCase);
            });
        }

        public static bool IsPlainName(string value) =>
            !string.IsNullOrWhiteSpace(value) &&
            string.Equals(value, Path.GetFileName(value), StringComparison.Ordinal) &&
            value.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]) < 0 &&
            value is not "." and not "..";

        private static IReadOnlyList<string> FindFiles(string dataType, string extension) =>
            GetTypeDirectories(dataType)
                .Where(Directory.Exists)
                .SelectMany(x => Directory.EnumerateFiles(x, $"*{extension}", SearchOption.TopDirectoryOnly))
                .Select(Path.GetFileName)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Where(x => dataType != PythonType || !FormerPythonScriptNames.ContainsKey(x!))
                .Where(x => !string.Equals(dataType, DemoPromptType, StringComparison.OrdinalIgnoreCase) ||
                            !IsLocalizedPromptFileName(x!))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(x => x, StringComparer.OrdinalIgnoreCase)
                .ToList()!;

        private static IEnumerable<string> GetTypeDirectories(string dataType)
        {
            if (dataType == SkillProjectType)
            {
                var skillDirectory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsSkillProjectDirectory)?.Value;
                return string.IsNullOrWhiteSpace(skillDirectory) ? [] : [skillDirectory];
            }

            return GetDataDirectories().Select(directory => Path.Combine(directory, dataType));
        }

        private static IEnumerable<string> GetDataDirectories()
        {
            var distributedDirectory = FlowBloxOptions.GetOptionInstance().GetOption(OptionsConstants.PathsDistributedDataDirectory)?.Value;
            return GetApplicationDataDirectories()
                .Prepend(distributedDirectory)
                .Where(directory => !string.IsNullOrWhiteSpace(directory))
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }

        private static bool IsLocalizedPromptFileName(string fileName)
        {
            var nameWithoutExtension = Path.GetFileNameWithoutExtension(fileName);
            var localizationExtension = Path.GetExtension(nameWithoutExtension);
            return localizationExtension.Length == 3 &&
                   localizationExtension[0] == '.' &&
                   localizationExtension[1..].All(char.IsLetter);
        }

        private static IReadOnlyList<string> GetApplicationDataDirectories()
        {
            var candidates = new List<string>
            {
                Path.Combine(GlobalPaths.CurrentDirectory, "data"),
                Path.Combine(AppContext.BaseDirectory, "data")
            };
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory != null)
            {
                candidates.Add(Path.Combine(directory.FullName, "FlowBlox.Build", "data"));
                directory = directory.Parent;
            }

            return candidates
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(Directory.Exists)
                .ToList();
        }

        private static void ValidateRequest(string dataType, string fileName)
        {
            if (!IsPlainName(dataType))
                throw new InvalidOperationException("dataType must be a plain data directory name.");
            if (!IsSupportedType(dataType))
                throw new InvalidOperationException(
                    $"Distributed data type '{dataType}' is not supported. Supported types: {string.Join(", ", SupportedTypes.Keys)}.");
            if (!IsPlainName(fileName) || string.IsNullOrWhiteSpace(Path.GetExtension(fileName)))
                throw new InvalidOperationException("fileName must be a plain filename with an extension and without a path.");
        }
    }

    public sealed record DistributedDataType(string Name, IReadOnlyList<string> FileNames);
}

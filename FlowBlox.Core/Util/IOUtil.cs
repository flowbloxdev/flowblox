using FlowBlox.Core.Extensions;

namespace FlowBlox.Core.Util
{
    public static class IOUtil
    {
        /// <summary>
        /// Returns a list of file names (not full paths) matching the given filter in the specified directory.
        /// </summary>
        /// <param name="directory">The directory to search in.</param>
        /// <param name="fileFilter">The file search pattern (e.g., "*.dll"). Defaults to "*.*".</param>
        /// <returns>List of file names (without path) in the given directory.</returns>
        public static List<string> GetFilesInDirectory(string directory, string fileFilter = "*.*")
        {
            directory = NormalizeDirectorySeparators(directory);
            List<string> result = new List<string>();

            DirectoryInfo di = new DirectoryInfo(directory);
            FileInfo[] rgFiles = di.GetFiles(fileFilter);
            foreach (FileInfo fi in rgFiles)
            {
                result.Add(fi.Name);
            }

            return result;
        }

        /// <summary>
        /// Recursively retrieves all file paths (relative to the initial base directory) that match the given filter.
        /// </summary>
        /// <param name="directory">The base directory to search recursively.</param>
        /// <param name="fileFilter">The file search pattern (e.g., "*.dll"). Defaults to "*.*".</param>
        /// <param name="parentDirectory">
        /// The relative path accumulated during recursion. Leave empty when calling externally. 
        /// This is used internally to build the relative paths.
        /// </param>
        /// <returns>
        /// A list of relative file paths using the current platform's separators.
        /// </returns>
        public static List<string> GetFilesInDirectoryRecursive(string directory, string fileFilter = "*.*", string parentDirectory = "")
        {
            var result = new List<string>();

            var filesInDirectory = GetFilesInDirectory(directory, fileFilter);
            parentDirectory = NormalizeDirectorySeparators(parentDirectory) ?? string.Empty;
            directory = NormalizeDirectorySeparators(directory);
            result.AddRange(filesInDirectory.Select(x => Path.Combine(parentDirectory, x)));

            foreach (var subDirectory in Directory.GetDirectories(directory))
            {
                var subDirectoryName = Path.GetFileName(subDirectory);
                var newParentDirectory = Path.Combine(parentDirectory, subDirectoryName);
                result.AddRange(GetFilesInDirectoryRecursive(subDirectory, fileFilter, newParentDirectory));
            }

            return result;
        }


        public static string GetValidFileName(string fileName)
        {
            foreach (char c in Path.GetInvalidFileNameChars().Concat([' ', '.']))
            {
                fileName = fileName.Replace(c, '_');
            }
            return fileName;
        }

        public static void CopyDirectory(string source, string target)
        {
            source = NormalizeDirectorySeparators(source);
            target = NormalizeDirectorySeparators(target);
            var stack = new Stack<Folders>();
            stack.Push(new Folders(source, target));

            while (stack.Count > 0)
            {
                var folders = stack.Pop();

                if (!Directory.Exists(folders.Target))
                    Directory.CreateDirectory(folders.Target);

                foreach (var file in Directory.GetFiles(folders.Source, "*.*"))
                {
                    File.Copy(file, Path.Combine(folders.Target, Path.GetFileName(file)), true);
                }

                foreach (var folder in Directory.GetDirectories(folders.Source))
                {
                    stack.Push(new Folders(folder, Path.Combine(folders.Target, Path.GetFileName(folder))));
                }
            }
        }

        /// <summary>
        /// Normalizes configured separators before asking the platform for an absolute path.
        /// Invalid paths retain Path.GetFullPath's exception behavior.
        /// </summary>
        public static string GetFullPath(string path) =>
            Path.GetFullPath(NormalizeDirectorySeparators(path));

        /// <summary>
        /// Resolves a configured relative path against a native absolute base directory.
        /// </summary>
        public static string GetFullPath(string path, string basePath) =>
            Path.GetFullPath(NormalizeDirectorySeparators(path), NormalizeDirectorySeparators(basePath));

        public static string NormalizePath(string path, bool trimTrailingDirectorySeparator = false)
        {
            if (string.IsNullOrWhiteSpace(path))
                return string.Empty;

            var replacedSeparators = NormalizeDirectorySeparators(path).Trim();

            string normalizedPath;
            try
            {
                normalizedPath = Path.GetFullPath(replacedSeparators);
            }
            catch
            {
                normalizedPath = replacedSeparators;
            }

            return trimTrailingDirectorySeparator
                ? Path.TrimEndingDirectorySeparator(normalizedPath)
                : normalizedPath;
        }

        /// <summary>
        /// Accepts either separator in configured filesystem paths without making relative paths absolute.
        /// Do not apply to shell commands, URLs, regular expressions or archive entry names.
        /// </summary>
        public static string NormalizeDirectorySeparators(string path) =>
            NormalizeDirectorySeparators(path, Path.DirectorySeparatorChar);

        internal static string NormalizeDirectorySeparators(string path, char directorySeparator)
        {
            if (directorySeparator != '/' && directorySeparator != '\\')
                throw new ArgumentOutOfRangeException(nameof(directorySeparator));

            var alternateSeparator = directorySeparator == '/' ? '\\' : '/';
            return path?.Replace(alternateSeparator, directorySeparator);
        }

        public static string EnsureTrailingDirectorySeparator(string directoryPath)
        {
            if (string.IsNullOrWhiteSpace(directoryPath))
                return directoryPath;

            directoryPath = NormalizeDirectorySeparators(directoryPath);

            return directoryPath.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? directoryPath
                : directoryPath + Path.DirectorySeparatorChar;
        }
    }
}

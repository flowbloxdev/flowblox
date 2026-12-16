using System.Security.Cryptography;
using System.Text;

namespace FlowBlox.Core.Util.LocalAI.Master;

internal static class OnnxModelIdentity
{
    internal static string ResolveFolder(string path)
    {
        var directory = new DirectoryInfo(Path.GetFullPath(path));
        if (!directory.Exists)
            throw new DirectoryNotFoundException($"ONNX model directory does not exist: {path}");
        if (directory.Parent == null)
            return directory.FullName;

        var target = directory.ResolveLinkTarget(returnFinalTarget: true);
        if (target != null)
            return ResolveFolder(target.FullName);

        return Path.Combine(ResolveFolder(directory.Parent.FullName), directory.Name);
    }

    internal static string CreateKey(OnnxInferenceRequest request)
    {
        var folder = ResolveFolder(request.ModelFolder);
        request.ModelFolder = folder;
        var identity = new StringBuilder();
        identity.Append(request.ModelKind).Append('|').Append(request.Provider).Append('|');
        identity.Append(OperatingSystem.IsWindows() ? folder.ToUpperInvariant() : folder);

        // Package metadata is cheap to inspect; never hash multi-GB weights on every inference.
        foreach (var directory in new[] { folder, Path.Combine(folder, "onnx") }.Where(Directory.Exists))
        {
            foreach (var path in Directory.EnumerateFiles(directory).OrderBy(path => path, StringComparer.Ordinal))
            {
                var file = new FileInfo(path);
                identity.Append('|').Append(file.Name).Append(':').Append(file.Length).Append(':').Append(file.LastWriteTimeUtc.Ticks);
            }
        }
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity.ToString())));
    }
}

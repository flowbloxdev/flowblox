namespace FlowBlox.Core.Util.Updates
{
    public sealed class DownloadedInstallerUpdate
    {
        public string? Version { get; set; }

        public string? FileName { get; set; }

        public long Length { get; set; }
    }
}

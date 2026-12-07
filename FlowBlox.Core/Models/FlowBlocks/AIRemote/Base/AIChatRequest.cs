namespace FlowBlox.Core.Models.FlowBlocks.AIRemote.Base
{
    public sealed class AIChatRequest
    {
        public List<AIChatMessage> SystemMessages { get; } = new();
        public List<AIChatMessage> Messages { get; } = new();
        public string Model { get; set; }
        public double? Temperature { get; set; }
        public int? MaxTokens { get; set; }
        public int? TimeoutSecondsOverride { get; set; }
        /// <summary>
        /// Additional provider attempts for transient transport failures, within the request timeout.
        /// </summary>
        public int TransportRetryCount { get; set; }
        public string Source { get; set; } = string.Empty;
        public Dictionary<string, object> Meta { get; set; } = new();
    }
}

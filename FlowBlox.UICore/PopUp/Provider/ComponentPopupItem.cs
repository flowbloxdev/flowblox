namespace FlowBlox.UICore.PopUp.Provider
{
    public class ComponentPopupItem
    {
        public ComponentPopupItem(string headline, string description, byte[] image)
        {
            Headline = headline;
            Description = description;
            Image = image;
        }

        public string Headline { get; }

        /// <summary>
        /// Markdown content for the step. Format hyperlinks as [label](url).
        /// </summary>
        public string Description { get; }

        public byte[] Image { get; }
    }
}

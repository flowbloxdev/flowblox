namespace FlowBlox.Core.Models.FlowBlocks.Web.InternalWebBrowser
{
    /// <summary>
    /// Selenium settings specialized for Chrome-based browsers.
    /// </summary>
    public class ChromeWebBrowserSettingsDto : SeleniumWebBrowserSettingsDto
    {
        /// <summary>
        /// Enables Chrome's password manager. Disabled by default to avoid browser-owned
        /// credential prompts interfering with automated input.
        /// </summary>
        public bool EnablePasswordManager { get; set; }

        /// <summary>
        /// Enables Chrome's password leak checks. Disabled by default because their native
        /// warning dialog can block automated input, including in headless mode.
        /// </summary>
        public bool EnablePasswordLeakDetection { get; set; }

        /// <summary>
        /// Creates a default settings instance optimized for headless Chrome usage
        /// in typical CI / Docker scenarios.
        /// </summary>
        public static ChromeWebBrowserSettingsDto CreateDefault()
        {
            return new ChromeWebBrowserSettingsDto
            {
                HideCommandPromptWindow = true,
                Arguments = new List<string>
                {
                    "--headless",
                    "--disable-gpu",
                    "--window-size=1920,1200",
                    "--ignore-certificate-errors",
                    "--no-sandbox",
                    "--disable-dev-shm-usage"
                }
            };
        }
    }
}

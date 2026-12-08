using System.Globalization;
using System.Net.Http;
using FlowBlox.Core.Util.Resources;
using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Components;
using FlowBlox.Core.Models.FlowBlocks.Web;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Resources;
using FlowBlox.UICore.PopUp.Utilities;

namespace FlowBlox.UICore.PopUp.Implementations
{
    public class WebBrowserPopUpProvider :
        ComponentPopupProviderBase<WebBrowserFlowBlock>,
        IOptionsRegistration
    {
        private static readonly ChromeDriverDownloadCache ApplicationDownloadCache = new(new HttpClient());
        private readonly ChromeDriverDownloadCache _chromeDriverDownloadCache;

        public WebBrowserPopUpProvider() : this(ApplicationDownloadCache)
        {
        }

        internal WebBrowserPopUpProvider(ChromeDriverDownloadCache chromeDriverDownloadCache)
        {
            _chromeDriverDownloadCache = chromeDriverDownloadCache ?? throw new ArgumentNullException(nameof(chromeDriverDownloadCache));
        }

        public override string OptionKey => OptionsConstants.PopUpWebBrowserQuickStartCompleted;

        protected override string WindowTitle => Text("Window_Title");

        protected override IReadOnlyList<QuickStartStep> CreateItems(WebBrowserFlowBlock target)
        {
            return
            [
                new QuickStartStep(
                    Text("Step1_Headline"),
                    Text("Step1_Description"),
                    PopUpImageResourceHelper.GetImageData(WebBrowserPopUpImages.ResourceManager, nameof(WebBrowserPopUpImages.WebBrowserQuickStart_1))),
                new QuickStartStep(
                    Text("Step2_Headline"),
                    string.Format(
                        CultureInfo.CurrentCulture,
                        Text("Step2_Description"),
                        GlobalUrls.ChromeDownloads,
                        GlobalUrls.ChromeDriverDownloads,
                        GetLatestDriverDownloadParagraph()).TrimEnd(),
                    PopUpImageResourceHelper.GetImageData(WebBrowserPopUpImages.ResourceManager, nameof(WebBrowserPopUpImages.WebBrowserQuickStart_2)))
            ];
        }

        /// <summary>
        /// Builds the optional Markdown paragraph for the latest Stable ChromeDriver for Windows.
        /// </summary>
        /// <remarks>
        /// Resolves the direct URL from <see cref="GlobalUrls.ChromeForTestingStableMetadata"/> with a synchronous five-second timeout.
        /// The application-wide, thread-safe cache retains success or failure until restart, allowing at most one request.
        /// On failure, the paragraph is empty; the general download-dashboard link remains in the surrounding step.
        /// Only metadata is cached, so paragraph localization follows the current culture.
        /// The link targets the latest Stable release; users should keep Chrome up to date.
        /// </remarks>
        private string GetLatestDriverDownloadParagraph()
        {
            var download = _chromeDriverDownloadCache.Get();
            if (download == null)
                return string.Empty;

            return string.Format(
                CultureInfo.CurrentCulture,
                Text("LatestChromeDriverDownloadParagraph"),
                download.Version,
                Environment.Is64BitOperatingSystem ? 64 : 32,
                download.Url.AbsoluteUri);
        }

        private static string Text(string key) =>
            FlowBloxResourceUtil.GetLocalizedString(key, typeof(WebBrowserPopUpTexts));

        public void OptionsInit(List<OptionElement> defaults, List<OptionElement> currentOptions)
        {
            defaults.Add(new OptionElement(
                "PopUp.WebBrowser.QuickStartCompleted",
                bool.FalseString,
                "Tracks whether the Web Browser quick-start guidance has been completed.",
                OptionElement.OptionType.Boolean,
                "Web Browser: Quick-Start completed"));
        }
    }
}

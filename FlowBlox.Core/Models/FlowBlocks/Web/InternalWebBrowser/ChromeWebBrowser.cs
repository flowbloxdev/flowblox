using FlowBlox.Core.Models.FlowBlocks.WebBrowser;
using OpenQA.Selenium.Chrome;

namespace FlowBlox.Core.Models.FlowBlocks.Web.InternalWebBrowser
{
    public class ChromeWebBrowser : WebBrowserBase, IDisposable
    {
        public ChromeWebBrowser(string serializedSettings): base()
        {
            var settings = DeserializeToSettings<ChromeWebBrowserSettingsDto>(serializedSettings);
            var driverPath = FindRequiredDriver("chromedriver", "SE_CHROMEDRIVER");
            var chromeDriverService = ChromeDriverService.CreateDefaultService(Path.GetDirectoryName(driverPath), Path.GetFileName(driverPath));
            chromeDriverService.HideCommandPromptWindow = settings.HideCommandPromptWindow;

            var chromeOptions = new ChromeOptions();
            // Browser-owned password dialogs can consume trusted input without a Selenium error,
            // including in headless mode. Credentials are supplied by the flow, not Chrome.
            chromeOptions.AddUserProfilePreference("credentials_enable_service", settings.EnablePasswordManager);
            chromeOptions.AddUserProfilePreference("profile.password_manager_enabled", settings.EnablePasswordManager);
            chromeOptions.AddUserProfilePreference("profile.password_manager_leak_detection", settings.EnablePasswordLeakDetection);

            if (settings.Arguments != null)
            {
                foreach (var arg in settings.Arguments)
                {
                    if (!string.IsNullOrWhiteSpace(arg))
                    {
                        chromeOptions.AddArgument(arg.Trim());
                    }
                }
            }

            driver = new ChromeDriver(chromeDriverService, chromeOptions);

            InitWebDriverWait();
        }
    }
}

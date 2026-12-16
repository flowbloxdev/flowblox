using FlowBlox.Core.Models.FlowBlocks.WebBrowser;
using OpenQA.Selenium;

namespace FlowBloxTest.FlowBlocks.Web;

internal sealed class EnterTextTestBrowser : WebBrowserBase
{
    public EnterTextTestBrowser(IWebDriver webDriver)
    {
        driver = webDriver;
    }
}

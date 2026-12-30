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
        public override string OptionKey => OptionsConstants.PopUpWebBrowserQuickStartCompleted;

        protected override string WindowTitle => Text("Window_Title");

        protected override IReadOnlyList<ComponentPopupItem> CreateItems(WebBrowserFlowBlock target)
        {
            return
            [
                new ComponentPopupItem(
                    Text("Step1_Headline"),
                    Text("Step1_Description"),
                    PopUpImageResourceHelper.GetImageSource(WebBrowserPopUpImages.ResourceManager, nameof(WebBrowserPopUpImages.WebBrowserQuickStart_1))),
                new ComponentPopupItem(
                    Text("Step2_Headline"),
                    Text("Step2_Description"),
                    PopUpImageResourceHelper.GetImageSource(WebBrowserPopUpImages.ResourceManager, nameof(WebBrowserPopUpImages.WebBrowserQuickStart_2)))
            ];
        }

        private static string Text(string key) => PlatformGuidanceTexts.Get<WebBrowserPopUpTexts>(key);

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

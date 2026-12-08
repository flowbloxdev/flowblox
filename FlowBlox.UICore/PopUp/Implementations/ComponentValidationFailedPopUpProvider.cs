using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Interfaces;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Resources;
using FlowBlox.UICore.PopUp.Utilities;

namespace FlowBlox.UICore.PopUp.Implementations
{
    public class ComponentValidationFailedPopUpProvider :
        ComponentPopupProviderBase<IFlowBloxComponent>,
        IOptionsRegistration
    {
        public override QuickStartEvent PopupEvent => QuickStartEvent.ValidationFailed;

        public override string OptionKey => OptionsConstants.PopUpComponentValidationGuidanceCompleted;

        protected override string WindowTitle => ComponentValidationFailedPopUpTexts.Window_Title;

        protected override IReadOnlyList<QuickStartStep> CreateItems(IFlowBloxComponent target)
        {
            return
            [
                new QuickStartStep(
                    ComponentValidationFailedPopUpTexts.Step1_Headline,
                    ComponentValidationFailedPopUpTexts.Step1_Description,
                    PopUpImageResourceHelper.GetImageData(
                        ComponentValidationFailedPopUpImages.ResourceManager,
                        nameof(ComponentValidationFailedPopUpImages.ComponentValidationFailed_1))),
                new QuickStartStep(
                    ComponentValidationFailedPopUpTexts.Step2_Headline,
                    ComponentValidationFailedPopUpTexts.Step2_Description,
                    PopUpImageResourceHelper.GetImageData(
                        ComponentValidationFailedPopUpImages.ResourceManager,
                        nameof(ComponentValidationFailedPopUpImages.ComponentValidationFailed_2)))
            ];
        }

        public void OptionsInit(List<OptionElement> defaults, List<OptionElement> currentOptions)
        {
            defaults.Add(new OptionElement(
                "PopUp.Component.ValidationGuidanceCompleted",
                bool.FalseString,
                "Tracks whether guidance for saving without verification has been completed.",
                OptionElement.OptionType.Boolean,
                "Components: Validation guidance completed"));
        }
    }
}

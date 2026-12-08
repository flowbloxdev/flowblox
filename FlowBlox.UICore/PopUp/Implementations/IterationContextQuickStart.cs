using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Resources;
using FlowBlox.UICore.PopUp.Utilities;
using FlowBlox.UICore.ViewModels.ProjectPanel;

namespace FlowBlox.UICore.PopUp.Implementations
{
    public sealed class IterationContextQuickStart : ComponentPopupProviderBase<ProjectPanelWpfViewModel>
    {
        public override string OptionKey => "PopUp.IterationContext.QuickStartCompleted";
        public override QuickStartDisplayMode DisplayMode => QuickStartDisplayMode.OnDemand;
        protected override string WindowTitle => Text("Window_Title");
        public override string QuickStartTitle => WindowTitle;

        protected override IReadOnlyList<QuickStartStep> CreateItems(ProjectPanelWpfViewModel target) =>
            Enumerable.Range(1, 5)
                .Select(step => new QuickStartStep(
                    Text($"Step{step}_Headline"),
                    Text($"Step{step}_Description"),
                    PopUpImageResourceHelper.GetImageData(
                        IterationContextPopUpImages.ResourceManager,
                        $"IterationContextQuickStart_{step}")))
                .ToList();

        private static string Text(string key) =>
            FlowBloxResourceUtil.GetLocalizedString(key, typeof(IterationContextPopUpTexts));
    }
}

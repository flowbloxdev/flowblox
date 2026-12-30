using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Resources;
using FlowBlox.UICore.PopUp.Utilities;

namespace FlowBlox.UICore.PopUp.Implementations
{
    public static class IterationContextQuickStartContent
    {
        public static IReadOnlyList<ComponentPopupItem> CreateItems() =>
            Enumerable.Range(1, 5)
                .Select(step => new ComponentPopupItem(
                    Text($"Step{step}_Headline"),
                    Text($"Step{step}_Description"),
                    PopUpImageResourceHelper.GetImageSource(
                        IterationContextPopUpImages.ResourceManager,
                        $"IterationContextQuickStart_{step}")))
                .ToList();

        public static ComponentPopupContent CreateContent() => new(Text("Window_Title"), CreateItems());

        private static string Text(string key) =>
            FlowBloxResourceUtil.GetLocalizedString(key, typeof(IterationContextPopUpTexts));
    }
}

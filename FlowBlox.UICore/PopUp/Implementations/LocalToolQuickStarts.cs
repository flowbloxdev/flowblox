using System.Globalization;
using System.Resources;
using FlowBlox.Core;
using FlowBlox.Core.Constants;
using FlowBlox.Core.Models.Components.Knowledge.Embeddings;
using FlowBlox.Core.Models.FlowBlocks.AI;
using FlowBlox.Core.Models.FlowBlocks.IO;
using FlowBlox.Core.Models.QuickStarts;
using FlowBlox.Core.Util.Execution;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Resources;
using FlowBlox.UICore.PopUp.Utilities;

namespace FlowBlox.UICore.PopUp.Implementations;

internal sealed class PythonPopUpProvider : ComponentPopupProviderBase<PythonRuntime>
{
    public override string OptionKey => string.Empty;
    public override QuickStartDisplayMode DisplayMode => QuickStartDisplayMode.OnDemand;
    protected override string WindowTitle => LocalToolQuickStarts.Text("Python_Title");

    protected override IReadOnlyList<QuickStartStep> CreateItems(PythonRuntime target) =>
    [
        new QuickStartStep(
            LocalToolQuickStarts.Text("Python_Headline"),
            string.Format(CultureInfo.CurrentCulture, LocalToolQuickStarts.Text("Python_Description"), GlobalUrls.PythonDownloads),
            LocalToolQuickStarts.Image("PythonQuickStart_1"))
    ];
}

internal sealed class OnnxSetupPopUpProvider : OnnxSetupPopUpProviderBase<OnnxModelFlowBlock>;

internal sealed class OnnxEmbeddingSetupPopUpProvider : OnnxSetupPopUpProviderBase<OnnxTextEmbeddingProvider>;

internal abstract class OnnxSetupPopUpProviderBase<TComponent> : ComponentPopupProviderBase<TComponent>
{
    public override string OptionKey => string.Empty;
    public override QuickStartDisplayMode DisplayMode => QuickStartDisplayMode.OnDemand;
    protected override string WindowTitle => LocalToolQuickStarts.Text("Onnx_Title");

    protected override IReadOnlyList<QuickStartStep> CreateItems(TComponent target) =>
    [
        new QuickStartStep(
            LocalToolQuickStarts.Text("Onnx_Headline"),
            string.Format(CultureInfo.CurrentCulture, LocalToolQuickStarts.Text("Onnx_Description"),
                FlowBloxResourceUtil.GetLocalizedString("LocalAISetup_Action", typeof(FlowBloxTexts))),
            LocalToolQuickStarts.Image("OnnxSetupQuickStart_1"))
    ];
}

internal sealed class PdfOcrPopUpProvider : ComponentPopupProviderBase<PDF2TextFlowBlock>
{
    public override string OptionKey => string.Empty;
    public override QuickStartDisplayMode DisplayMode => QuickStartDisplayMode.OnDemand;
    protected override string WindowTitle => LocalToolQuickStarts.Text("Ocr_Title");

    protected override IReadOnlyList<QuickStartStep> CreateItems(PDF2TextFlowBlock target) =>
    [
        new QuickStartStep(
            LocalToolQuickStarts.Text("Ocr_Headline"),
            string.Format(CultureInfo.CurrentCulture, LocalToolQuickStarts.Text("Ocr_Description"),
                GlobalUrls.TesseractLanguageDownloads, GlobalUrls.TesseractFastLanguageFiles),
            LocalToolQuickStarts.Image("PdfOcrQuickStart_1"))
    ];
}

internal static class LocalToolQuickStarts
{
    private static readonly ResourceManager Images = new(
        "FlowBlox.UICore.PopUp.Resources.LocalToolPopUpImages", typeof(LocalToolQuickStarts).Assembly);

    internal static string Text(string key) =>
        FlowBloxResourceUtil.GetLocalizedString(key, typeof(LocalToolPopUpTexts));

    internal static byte[] Image(string key) => PopUpImageResourceHelper.GetImageData(Images, key);

}

using FlowBlox.Core.Models.QuickStarts;
using System.Globalization;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.PopUp.Provider;
using FlowBlox.UICore.PopUp.Resources;
using FlowBlox.UICore.PopUp.Utilities;

namespace FlowBlox.UICore.PopUp.Implementations
{
    internal static class MediaDownloadQuickStartContent
    {
        internal static string Text(string key) =>
            FlowBloxResourceUtil.GetLocalizedString(key, typeof(MediaDownloadPopUpTexts));

        internal static QuickStartStep Create(
            string headlineKey,
            string descriptionKey,
            string imageName,
            params object[] formatArguments)
        {
            var description = string.Format(
                CultureInfo.CurrentCulture,
                Text(descriptionKey),
                formatArguments);

            return new QuickStartStep(
                Text(headlineKey),
                description,
                PopUpImageResourceHelper.GetImageData(MediaDownloadPopUpImages.ResourceManager, imageName));
        }
    }
}

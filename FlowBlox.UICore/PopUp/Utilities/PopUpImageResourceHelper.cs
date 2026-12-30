using System.Resources;

namespace FlowBlox.UICore.PopUp.Utilities;

internal static class PopUpImageResourceHelper
{
    public static byte[] GetImageSource(ResourceManager resourceManager, string resourceName) =>
        resourceManager.GetObject(resourceName) as byte[];
}
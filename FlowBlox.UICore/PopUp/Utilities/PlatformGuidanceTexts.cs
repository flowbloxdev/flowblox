using System.Resources;
using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.PopUp.Utilities;

internal static class PlatformGuidanceTexts
{
    public static string Get<TResource>(string key)
    {
        var type = typeof(TResource);
        if (OperatingSystem.IsLinux())
        {
            var linux = new ResourceManager(type.FullName + ".linux", type.Assembly);
            var text = linux.GetString(key);
            if (!string.IsNullOrEmpty(text))
                return text;
        }

        return FlowBloxResourceUtil.GetLocalizedString(key, type);
    }
}

using FlowBlox.Core.Util.Resources;

namespace FlowBlox.UICore.Shared.Resources;

public sealed class EditValueTexts
{
    public static string Get(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(EditValueTexts));
}

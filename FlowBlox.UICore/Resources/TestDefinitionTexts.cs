namespace FlowBlox.UICore.Shared.Resources;

public sealed class TestDefinitionTexts
{
    public static string Get(string key) =>
        FlowBlox.Core.Util.Resources.FlowBloxResourceUtil.GetLocalizedString(key, typeof(TestDefinitionTexts));
}

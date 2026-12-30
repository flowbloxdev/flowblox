namespace FlowBlox.UICore.ViewModels;

/// <summary>
/// Keeps the retained diagnostic window outside the shared assistant model.
/// </summary>
public static class AiAssistantChatDesktopExtensions
{
    public static AiAssistantDebugViewModel CreateDebugViewModel(this AiAssistantChatViewModel chat)
    {
        var dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
        return new AiAssistantDebugViewModel(chat.DiagnosticService, chat, new InnerContentViewModel(),
            action => dispatcher.BeginInvoke(action));
    }
}

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Captures a UI synchronization context without depending on either desktop framework.
/// </summary>
public static class UiDispatch
{
    public static Action<Action> Capture(SynchronizationContext? context = null)
    {
        var target = context ?? SynchronizationContext.Current;
        return action =>
        {
            if (target != null && target != SynchronizationContext.Current)
                target.Post(_ => action(), null);
            else
                action();
        };
    }
}

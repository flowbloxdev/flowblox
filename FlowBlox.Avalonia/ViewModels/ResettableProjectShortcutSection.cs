using System;

namespace FlowBlox.AvaloniaDesktop.ViewModels;

public sealed class ResettableProjectShortcutSection : ProjectShortcutSection
{
    private readonly Action _reset;

    public ResettableProjectShortcutSection(Action reset, Action hide = null) : base(hide)
    {
        _reset = reset;
    }

    public override bool CanReset => true;

    public override void Reset() => _reset();
}

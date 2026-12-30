using System.Windows;
using FlowBlox.UICore.ViewModels.PSProjects;
using Microsoft.Win32;

namespace FlowBlox.UICore.ViewModels;

public sealed class PSProjectsViewModel : PSProjectsViewModelBase
{
    private readonly Window _owner;

    public PSProjectsViewModel() : base(false)
    {
    }

    public PSProjectsViewModel(Window owner, bool loadRemoteData = true) : base(loadRemoteData)
    {
        _owner = owner;
    }

    protected override void RequestClose() => _owner?.Close();

    protected override void Complete(PSProjectSelection selection)
    {
        if (_owner == null)
            return;
        _owner.Tag = selection;
        _owner.DialogResult = true;
    }

    protected override Task CopyTextAsync(string text)
    {
        Clipboard.SetText(text);
        return Task.CompletedTask;
    }

    protected override Task<bool> SaveDownloadAsync(string fileName, byte[] bytes)
    {
        var picker = new SaveFileDialog { FileName = fileName };
        if (picker.ShowDialog(_owner) != true)
            return Task.FromResult(false);
        System.IO.File.WriteAllBytes(picker.FileName, bytes);
        return Task.FromResult(true);
    }
}

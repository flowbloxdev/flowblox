using Avalonia.Controls;
using Avalonia.Input.Platform;
using FlowBlox.UICore.Avalonia.Utilities;
using FlowBlox.UICore.ViewModels.PSProjects;
using FlowBlox.Core.ExternalServices.FlowBloxWebApi.Models;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Shared.Resources;
using FlowBlox.UICore.Utilities;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class PSProjectsViewModel : global::FlowBlox.UICore.ViewModels.PSProjectsViewModelBase
{
    private readonly Window _owner;
    private readonly Action<PSProjectSelection> _complete;

    public IReadOnlyList<DisplayItem> ClassificationChoices { get; } =
    [
        new() { Value = null!, DisplayName = Text("AllFlows") },
        new() { Value = FbProjectClassification.Solution, DisplayName = Text("SolutionFlow") },
        new() { Value = FbProjectClassification.Function, DisplayName = Text("FunctionFlow") }
    ];

    public PSProjectsViewModel(Window owner, Action<PSProjectSelection> complete, bool loadRemoteData = true)
        : base(loadRemoteData)
    {
        _owner = owner;
        _complete = complete;
    }

    protected override void RequestClose() => _owner.Close(false);
    protected override void Complete(PSProjectSelection selection) => _complete(selection);
    protected override Task CopyTextAsync(string text) => _owner.Clipboard!.SetTextAsync(text);
    protected override Task<bool> SaveDownloadAsync(string fileName, byte[] bytes) =>
        StorageFiles.SaveBytesAsync(_owner, fileName, bytes);

    private static string Text(string key) => FlowBloxResourceUtil.GetLocalizedString(key, typeof(ProjectSpaceTexts));
}

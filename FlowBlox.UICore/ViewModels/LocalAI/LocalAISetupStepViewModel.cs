using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace FlowBlox.UICore.ViewModels.LocalAI;

public sealed class LocalAISetupStepViewModel : INotifyPropertyChanged
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string Status { get; private set; } = string.Empty;
    public bool CanOverwrite { get; init; }
    public bool OverwriteExisting { get; set; }
    public string Icon { get; private set; } = "ClockOutline";
    public string Color { get; private set; } = "#708090";

    public void Update(string status, string icon, string color)
    {
        Status = status;
        Icon = icon;
        Color = color;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(Color));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

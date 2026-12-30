using System.ComponentModel;
using System.Runtime.CompilerServices;
using FlowBlox.Core.Util.Vault;

namespace FlowBlox.UICore.ViewModels;

public sealed class VaultItem : INotifyPropertyChanged
{
    public VaultItem(VaultEntry entry) => Entry = entry;

    public VaultEntry Entry { get; }
    public string Name
    {
        get => Entry.Name;
        set => Set(Entry.Name, value, next => Entry.Name = next);
    }

    public string Description
    {
        get => Entry.Description;
        set => Set(Entry.Description, value, next => Entry.Description = next);
    }

    public string Value
    {
        get => Entry.Value;
        set => Set(Entry.Value, value, next => Entry.Value = next);
    }

    public bool IsPassword
    {
        get => Entry.IsPassword;
        set => Set(Entry.IsPassword, value, next => Entry.IsPassword = next);
    }

    public string Reference => Entry.Reference;
    public string Preview => IsPassword ? "\u2022\u2022\u2022\u2022\u2022\u2022\u2022\u2022" : Value;
    public event PropertyChangedEventHandler PropertyChanged;

    private void Set<T>(T previous, T value, Action<T> setter, [CallerMemberName] string name = null)
    {
        if (EqualityComparer<T>.Default.Equals(previous, value))
            return;

        setter(value);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Reference)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Preview)));
    }
}

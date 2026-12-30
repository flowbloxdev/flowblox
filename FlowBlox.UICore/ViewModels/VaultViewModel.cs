using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using FlowBlox.Core.DependencyInjection;
using FlowBlox.Core.Logging;
using FlowBlox.Core.Util.Vault;
using FlowBlox.Core.Util.Resources;
using FlowBlox.UICore.Enums;
using FlowBlox.UICore.Interfaces;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.ViewModels;

/// <summary>
/// Retains the Vault's working copy, naming and apply behavior for both desktop presentations.
/// </summary>
public sealed class VaultViewModel : INotifyPropertyChanged
{
    private readonly Action<IEnumerable<VaultEntry>> _save;
    private VaultItem _selectedEntry;
    private bool _isDirty;

    public VaultViewModel(
        IEnumerable<VaultEntry> entries = null,
        Action<IEnumerable<VaultEntry>> save = null)
    {
        _save = save ?? FlowBloxVault.Save;
        foreach (var entry in entries ?? FlowBloxVault.Load())
        {
            Entries.Add(CreateItem(new VaultEntry
            {
                Name = entry.Name,
                Description = entry.Description,
                Value = entry.Value,
                IsPassword = entry.IsPassword
            }));
        }
    }

    public ObservableCollection<VaultItem> Entries { get; } = new();
    public VaultItem SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (ReferenceEquals(_selectedEntry, value))
                return;

            _selectedEntry = value;
            Notify();
            Notify(nameof(HasSelection));
        }
    }

    public bool HasSelection => SelectedEntry != null;
    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (_isDirty == value)
                return;

            _isDirty = value;
            Notify();
        }
    }

    public event PropertyChangedEventHandler PropertyChanged;

    private VaultItem CreateItem(VaultEntry entry)
    {
        var item = new VaultItem(entry);
        item.PropertyChanged += ItemChanged;
        return item;
    }

    private void ItemChanged(object sender, PropertyChangedEventArgs args) => IsDirty = true;

    public void Add()
    {
        var index = 1;
        while (Entries.Any(entry => entry.Name.Equals("Value" + index, StringComparison.OrdinalIgnoreCase)))
            index++;

        var item = CreateItem(new VaultEntry { Name = "Value" + index });
        Entries.Add(item);
        SelectedEntry = item;
        IsDirty = true;
    }

    public void Delete()
    {
        if (SelectedEntry == null)
            return;

        SelectedEntry.PropertyChanged -= ItemChanged;
        Entries.Remove(SelectedEntry);
        SelectedEntry = null;
        IsDirty = true;
    }

    public async Task ApplyAsync()
    {
        try
        {
            foreach (var entry in Entries)
            {
                if (entry.Name?.Contains(' ') == true)
                {
                    entry.Name = string.Concat(entry.Name
                        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
                        .Select(word => char.ToUpperInvariant(word[0]) + word[1..]));
                }
            }

            _save(Entries.Select(entry => entry.Entry));
            IsDirty = false;
        }
        catch (ArgumentException)
        {
            await ShowMessageAsync("InvalidNames", FlowBloxMessageBoxTypes.Warning);
        }
        catch (Exception exception)
        {
            FlowBloxLogManager.Instance.GetLogger().Error("Failed to save local Vault entries.", exception);
            await ShowMessageAsync("SaveError", FlowBloxMessageBoxTypes.Error);
        }
    }

    public async Task<bool> CanCloseAsync() => !IsDirty ||
        await ShowMessageAsync("DiscardChanges", FlowBloxMessageBoxTypes.Question) == FlowBloxMessageBoxDialogResult.Yes;

    private static Task<FlowBloxMessageBoxDialogResult> ShowMessageAsync(string key, FlowBloxMessageBoxTypes type) =>
        FlowBloxServiceLocator.Instance.GetService<IFlowBloxMessageBoxService>().ShowMessageBoxAsync(
            FlowBloxResourceUtil.GetLocalizedString(key, typeof(VaultTexts)),
            FlowBloxResourceUtil.GetLocalizedString("Title", typeof(VaultTexts)), type);

    private void Notify([CallerMemberName] string name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

using System.Collections.ObjectModel;
using System.ComponentModel;
using FlowBlox.Core.Models.Components;
using FlowBlox.UICore.Shared.Resources;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class UnusedRequiredFieldsViewModel : INotifyPropertyChanged
{
    private bool _updatingSelection;

    public UnusedRequiredFieldsViewModel(IEnumerable<FieldElement> fields)
    {
        foreach (var field in fields.OrderBy(field => field.Source?.Name).ThenBy(field => field.Name))
        {
            var row = new UnusedRequiredFieldRow(field);
            row.PropertyChanged += RowChanged;
            Rows.Add(row);
        }
    }

    public ObservableCollection<UnusedRequiredFieldRow> Rows { get; } = new();
    public bool CanSelectAll => Rows.Any(row => !row.IsSelected);
    public bool CanDeselectAll => Rows.Any(row => row.IsSelected);
    public string ContinueText => UnusedFieldsTexts.Get(CanDeselectAll ? "Button_RemoveAndContinue" : "Button_Continue");

    public bool? AllSelected
    {
        get => CanDeselectAll ? CanSelectAll ? null : true : false;
        set
        {
            if (value.HasValue)
                SelectAll(value.Value);
        }
    }

    public void SelectAll(bool selected)
    {
        _updatingSelection = true;
        try
        {
            foreach (var row in Rows)
                row.IsSelected = selected;
        }
        finally
        {
            _updatingSelection = false;
        }
        NotifySelection();
    }

    public IReadOnlyList<FieldElement> GetSelectedFields() => Rows.Where(row => row.IsSelected).Select(row => row.Field).ToList();

    private void RowChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (!_updatingSelection)
            NotifySelection();
    }

    private void NotifySelection()
    {
        foreach (var property in new[] { nameof(CanSelectAll), nameof(CanDeselectAll), nameof(AllSelected), nameof(ContinueText) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

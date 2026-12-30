using System.ComponentModel;
using FlowBlox.Core.Models.Components;

namespace FlowBlox.UICore.Avalonia.ViewModels;

public sealed class UnusedRequiredFieldRow(FieldElement field) : INotifyPropertyChanged
{
    private bool _isSelected;

    public FieldElement Field { get; } = field;
    public string FieldName => Field.Name;
    public string FullyQualifiedName => Field.FullyQualifiedName;
    public string FieldType => Field.FieldType?.FieldType.ToString() ?? string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

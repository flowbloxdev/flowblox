using System.Collections.ObjectModel;
using System.ComponentModel.DataAnnotations;
using FlowBlox.Core.Attributes;
using FlowBlox.Core.Models.Base;

namespace FlowBlox.Avalonia.IntegrationTests;

/// <summary>
/// Supplies isolated grid, association and nested-list inputs for generated native forms.
/// </summary>
public sealed class NativePropertyCollectionSettings : FlowBloxReactiveObject
{
    public NativePropertyCollectionSettings()
    {
        for (var index = 0; index < 32; index++)
            Rows.Add(new NativePropertyRow { Name = "Row " + index, Count = 7 });
    }

    [Display(Name = "Rows", Order = 1)]
    [FlowBloxDataGrid(ColumnMemberNames = new[] { nameof(NativePropertyRow.Name), nameof(NativePropertyRow.Count) }, IsMovable = true)]
    public ObservableCollection<NativePropertyRow> Rows { get; set; } = new();

    [Display(Name = "Linked row", Order = 2)]
    [FlowBloxAssociation(Operations = UIOperations.Link | UIOperations.Unlink)]
    [FlowBloxItemsSource(Method = nameof(GetRows))]
    public NativePropertyRow LinkedRow { get; set; }

    [Display(Name = "Details", Order = 3)]
    [FlowBloxListView(ColumnMemberNames = new[] { nameof(NativePropertyRow.Name) }, SplitMode = true)]
    public ObservableCollection<NativePropertyRow> Details { get; set; } = new()
    {
        new NativePropertyRow { Name = "First detail", Count = 7 },
        new NativePropertyRow { Name = "Second detail", Count = 9 }
    };

    public ObservableCollection<NativePropertyRow> GetRows() => Rows;
}

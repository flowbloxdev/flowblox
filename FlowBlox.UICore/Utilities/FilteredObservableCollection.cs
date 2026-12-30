using System.Collections.ObjectModel;
using System.Collections.Specialized;

namespace FlowBlox.UICore.Shared.Utilities;

/// <summary>
/// Presents a refreshable subset without depending on WPF's ICollectionView.
/// Existing item identities and order are retained during filter changes.
/// </summary>
public sealed class FilteredObservableCollection<T> : ObservableCollection<T>, IDisposable
{
    private readonly ObservableCollection<T> _source;
    private readonly Predicate<T> _filter;

    public FilteredObservableCollection(ObservableCollection<T> source, Predicate<T> filter)
    {
        _source = source;
        _filter = filter;
        _source.CollectionChanged += SourceChanged;
        Refresh();
    }

    private void SourceChanged(object sender, NotifyCollectionChangedEventArgs args) => Refresh();

    public void Refresh()
    {
        var desired = _source.Where(item => _filter(item)).ToList();
        for (var index = Count - 1; index >= 0; index--)
        {
            if (!desired.Contains(this[index]))
                RemoveAt(index);
        }
        for (var index = 0; index < desired.Count; index++)
        {
            var item = desired[index];
            var existing = IndexOf(item);
            if (existing < 0)
                Insert(index, item);
            else if (existing != index)
                Move(existing, index);
        }
    }

    public void Dispose() => _source.CollectionChanged -= SourceChanged;
}

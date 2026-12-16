namespace FlowBlox.UICore.ViewModels.ProjectPanel
{
    public sealed class FlowBlockRenderRowViewModel : System.ComponentModel.INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _searchTerm = string.Empty;
        private bool _isCurrentSearchResult;

        public FlowBlockRenderRowViewModel(
            string kind,
            string label,
            string value,
            string tooltip = null,
            object target = null,
            string preselectedProperty = null,
            object preselectedInstance = null,
            object parent = null)
        {
            Kind = kind;
            Label = label;
            Value = value;
            Tooltip = tooltip ?? value;
            Target = target;
            Parent = parent;
            PreselectedProperty = preselectedProperty;
            PreselectedInstance = preselectedInstance;
        }

        public string Kind { get; }
        public string Label { get; }
        public string Value { get; }
        public string Tooltip { get; }
        public string EffectiveTooltip => string.Equals(Kind, "header", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(Tooltip)
            ? null
            : Tooltip;
        public object Target { get; }
        public object Parent { get; }
        public string PreselectedProperty { get; }
        public object PreselectedInstance { get; }
        public bool CanNavigate => Target != null;
        public bool CanCopyValue => !string.IsNullOrEmpty(Value);
        public string SearchTerm
        {
            get => _searchTerm;
            set
            {
                if (_searchTerm == value)
                    return;
                _searchTerm = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(SearchTerm)));
            }
        }

        public bool IsCurrentSearchResult
        {
            get => _isCurrentSearchResult;
            set
            {
                if (_isCurrentSearchResult == value)
                    return;
                _isCurrentSearchResult = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsCurrentSearchResult)));
            }
        }

        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (_isSelected == value)
                    return;

                _isSelected = value;
                PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(IsSelected)));
            }
        }

        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
    }
}
